using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.IO.Enumeration;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using static AssetStudio.ImportHelper;

namespace AssetStudio
{
    public class VersionPromptEventArgs : EventArgs
    {
        public string FileName { get; set; }
        public string UserProvidedVersion { get; set; }
        public bool Cancelled { get; set; }
    }

    public class AssetsManager
    {
        public Game Game;
        public event EventHandler<VersionPromptEventArgs> OnVersionPrompt;
        public bool Silent = false;
        public bool SkipProcess = false;
        public bool ResolveDependencies = false;
        public string SpecifyUnityVersion;
        public string DefaultVersion; // Fallback version for stripped files
        private string detectedFolderVersion; // Version detected from globalgamemanagers or bundles
        public CancellationTokenSource tokenSource = new CancellationTokenSource();
        public List<SerializedFile> assetsFileList = new List<SerializedFile>();

        // Thread-safe collections for parallel file loading
        private readonly object assetsFileListLock = new object();
        private readonly object importFilesLock = new object();
        private readonly object versionDetectionLock = new object();

        internal Dictionary<string, int> assetsFileIndexCache = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        internal ConcurrentDictionary<string, BinaryReader> resourceFileReaders = new ConcurrentDictionary<string, BinaryReader>(StringComparer.OrdinalIgnoreCase);
        // Unity 6000.7 and up: the shared type sub-trees every loaded file holds, by hash
        internal ConcurrentDictionary<string, SerializedFile.TypeTreeInfo> sharedSubTrees = new ConcurrentDictionary<string, SerializedFile.TypeTreeInfo>(StringComparer.OrdinalIgnoreCase);

        internal List<string> importFiles = new List<string>();
        internal ConcurrentDictionary<string, byte> importFilesHash = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        internal ConcurrentDictionary<string, byte> noexistFiles = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        internal ConcurrentDictionary<string, byte> assetsFileListHash = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);

        // Folders the current load started from: the Unity version search works from them
        private readonly List<string> loadRoots = new List<string>();
        // Unity version found by scanning a folder ("" = none). Kept across Clear() so the CLI,
        // which loads and clears one file at a time, scans each folder once.
        private readonly ConcurrentDictionary<string, string> folderVersionCache = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // Position of each source file in load order; decides list order and which duplicate wins
        private readonly ConcurrentDictionary<string, int> importOrder = new ConcurrentDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private int nextImportOrder;
        // fileName -> index in assetsFileList, guarded by assetsFileListLock
        private readonly Dictionary<string, int> assetsFileIndexByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public void LoadFiles(params string[] files)
        {
            if (Silent)
            {
                Logger.Silent = true;
                Progress.Silent = true;
            }

            // Folders given with or instead of files (e.g. two folders dropped on the GUI)
            // load what is inside them; opening a folder as a file used to crash the load.
            var paths = new List<string>();
            loadRoots.Clear();
            foreach (var file in files)
            {
                if (Directory.Exists(file))
                {
                    var folder = Path.GetFullPath(file);
                    AddLoadRoot(folder);
                    MergeSplitAssets(folder, true);
                    paths.AddRange(ListFilesToLoad(folder));
                }
                else
                {
                    AddLoadRoot(Path.GetDirectoryName(Path.GetFullPath(file)));
                    paths.Add(file);
                }
            }

            if (paths.Count > 0)
            {
                var path = Path.GetDirectoryName(Path.GetFullPath(paths[0]));
                MergeSplitAssets(path);
                var toReadFile = ProcessingSplitFiles(paths);
                if (ResolveDependencies)
                    toReadFile = AssetsHelper.ProcessDependencies(toReadFile);
                Load(toReadFile);
            }

            if (Silent)
            {
                Logger.Silent = false;
                Progress.Silent = false;
            }
        }

        public void LoadFolder(string path)
        {
            if (Silent)
            {
                Logger.Silent = true;
                Progress.Silent = true;
            }

            loadRoots.Clear();
            AddLoadRoot(Path.GetFullPath(path));

            MergeSplitAssets(path, true);
            var files = ListFilesToLoad(path);
            var toReadFile = ProcessingSplitFiles(files);
            Load(toReadFile);

            if (Silent)
            {
                Logger.Silent = false;
                Progress.Silent = false;
            }
        }

        private void Load(string[] files)
        {
            lock (assetsFileListLock)
            {
                RebuildFileIndex();
            }
            foreach (var file in files)
            {
                Logger.Verbose($"caching {file} path and name to filter out duplicates");
                lock (importFilesLock)
                {
                    RecordImportOrder(file);
                    importFiles.Add(file);
                }

                importFilesHash.TryAdd(Path.GetFileName(file), 0);
            }

            Progress.Reset();

            // Parallel file loading with dynamic dependency handling
            // Files are processed in waves: load current batch in parallel, 
            // then process any new dependencies that were discovered
            int processedCount = 0;
            int totalProgress = 0;

            while (processedCount < importFiles.Count)
            {
                if (tokenSource.IsCancellationRequested)
                {
                    Logger.Info(Locale.T("Loading files has been aborted !!"));
                    break;
                }

                // Get current batch of files to process
                int currentBatchEnd;
                lock (importFilesLock)
                {
                    currentBatchEnd = importFiles.Count;
                }

                // Process this batch in parallel
                var options = new ParallelOptions
                {
                    MaxDegreeOfParallelism = Environment.ProcessorCount,
                    CancellationToken = tokenSource.Token
                };

                try
                {
                    Parallel.For(processedCount, currentBatchEnd, options, i =>
                    {
                        string fileToLoad;
                        lock (importFilesLock)
                        {
                            fileToLoad = importFiles[i];
                        }
                        try
                        {
                            LoadFile(fileToLoad);
                        }
                        catch (Exception e) when (e is not OperationCanceledException)
                        {
                            // One unreadable file (locked, access denied, a folder) must not abort the whole load
                            Logger.Error($"Error while loading {fileToLoad}", e);
                        }

                        int progress = Interlocked.Increment(ref totalProgress);
                        // Use approximate count since it may grow
                        Progress.Report(progress, Math.Max(progress, importFiles.Count));
                    });
                }
                catch (OperationCanceledException)
                {
                    Logger.Info(Locale.T("Loading files has been aborted !!"));
                    break;
                }

                processedCount = currentBatchEnd;
            }

            lock (assetsFileListLock)
            {
                // Threads finish in any order: put the files back in load order, so object lists,
                // export order and which duplicate gets a " (1)" suffix are the same on every run.
                var ordered = assetsFileList
                    .OrderBy(ImportOrderOf)
                    .ThenBy(f => f.fileName, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                assetsFileList.Clear();
                assetsFileList.AddRange(ordered);
                RebuildFileIndex();
                assetsFileIndexCache.Clear();
            }

            importFiles.Clear();
            importFilesHash.Clear();
            noexistFiles.Clear();
            assetsFileListHash.Clear();
            AssetsHelper.ClearOffsets();

            // Unity 6000.5 and up: type trees stored outside their file, and shared sub-trees, from any loaded file
            foreach (var assetsFile in assetsFileList.Where(x => x.HasPendingTypeTrees))
            {
                assetsFile.ResolveTypeTrees();
            }

            if (!SkipProcess)
            {
                ReadAssets();
                ProcessAssets();
            }
        }

        /// <summary>
        /// "0.0.0" is the placeholder Unity writes when a build strips its version
        /// (BuildAssetBundleOptions.AssetBundleStripUnityVersion), and "5.x.x" is a generic
        /// header value: neither is a version files can be parsed with.
        /// </summary>
        public static bool IsUsableUnityVersion(string version)
        {
            if (string.IsNullOrEmpty(version))
            {
                return false;
            }
            var match = Regex.Match(version, @"^(\d+)\.(\d+)\.(\d+)");
            return match.Success && int.Parse(match.Groups[1].Value) > 0;
        }

        /// <summary>
        /// Every file under root to load: skips folders it cannot read, and loose copies of
        /// bundles unpacked next to them (folders named like "x.bundle_unpacked") so their
        /// CAB files don't load twice. Open such a folder directly to load it.
        /// </summary>
        public static List<string> ListFilesToLoad(string root)
        {
            var skipped = 0;
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = 0,
                MatchType = MatchType.Win32,
            };
            var files = new FileSystemEnumerable<string>(root, (ref FileSystemEntry entry) => entry.ToFullPath(), options)
            {
                ShouldIncludePredicate = (ref FileSystemEntry entry) => !entry.IsDirectory,
                ShouldRecursePredicate = (ref FileSystemEntry entry) =>
                {
                    if (IsUnpackedBundleFolder(entry.FileName.ToString()))
                    {
                        skipped++;
                        return false;
                    }
                    return true;
                },
            }.ToList();
            if (skipped > 0)
            {
                Logger.Info($"Skipped {skipped} unpacked bundle folder(s) (*.bundle_unpacked etc.) under {root}; open one directly to load it");
            }
            return files;
        }

        private static readonly string[] unpackedBundleSuffixes = { ".bundle_unpacked", ".unity3d_unpacked", ".ab_unpacked", ".assetbundle_unpacked", ".assets_unpacked" };

        private static bool IsUnpackedBundleFolder(string folderName) =>
            unpackedBundleSuffixes.Any(suffix => folderName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));

        private static bool IsInsideUnpackedBundleFolder(string path)
        {
            var dir = Path.GetDirectoryName(path);
            return !string.IsNullOrEmpty(dir) && dir.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(IsUnpackedBundleFolder);
        }

        private void AddLoadRoot(string folder)
        {
            if (!string.IsNullOrEmpty(folder) && !loadRoots.Contains(folder, StringComparer.OrdinalIgnoreCase))
            {
                loadRoots.Add(folder);
            }
        }

        // Called under importFilesLock
        private void RecordImportOrder(string file)
        {
            importOrder.TryAdd(Path.GetFullPath(file), nextImportOrder++);
        }

        private int ImportOrderOf(SerializedFile file)
        {
            var source = file.originalPath ?? file.fullName;
            return source != null && importOrder.TryGetValue(Path.GetFullPath(source), out var order) ? order : int.MaxValue;
        }

        // Called under assetsFileListLock
        private void RebuildFileIndex()
        {
            assetsFileIndexByName.Clear();
            for (var i = 0; i < assetsFileList.Count; i++)
            {
                assetsFileIndexByName[assetsFileList[i].fileName] = i;
            }
        }

        // Called under assetsFileListLock. Adds the file, or decides between it and a file of the
        // same name: a copy from a bundle beats a loose copy, otherwise the one earlier in load
        // order wins whichever thread got here first. Returns false if the new file was dropped.
        private bool AddOrReplaceAssetsFile(SerializedFile assetsFile, string source)
        {
            if (!assetsFileIndexByName.TryGetValue(assetsFile.fileName, out var index))
            {
                assetsFileIndexByName[assetsFile.fileName] = assetsFileList.Count;
                assetsFileListHash.TryAdd(assetsFile.fileName, 0);
                assetsFileList.Add(assetsFile);
                return true;
            }

            var existing = assetsFileList[index];
            var replace = existing.IsFromBundle != assetsFile.IsFromBundle
                ? assetsFile.IsFromBundle
                : ImportOrderOf(assetsFile) < ImportOrderOf(existing);
            if (!replace)
            {
                Logger.Info($"Skipping {source} ({assetsFile.fileName}): already have the {(existing.IsFromBundle ? "bundle" : "standalone")} copy from {existing.originalPath ?? existing.fullName}");
                return false;
            }

            Logger.Info($"Using {source} for {assetsFile.fileName} instead of {existing.originalPath ?? existing.fullName}");
            assetsFileList[index] = assetsFile;
            existing.reader?.Dispose();
            return true;
        }

        /// <summary>
        /// Looks for the real Unity version near the loaded files, for files whose version is
        /// stripped: first inside each load folder (globalgamemanagers, data.unity3d, a few
        /// bundles), then up to four parent folders and their *_Data folders, where the player's
        /// own data files keep the version even when its bundles strip it
        /// (e.g. StreamingAssets/aa/... -> SNAP_Data/data.unity3d). Each folder is scanned once.
        /// </summary>
        private string FindUnityVersionNearLoad()
        {
            foreach (var root in loadRoots)
            {
                var version = folderVersionCache.GetOrAdd(root, ScanForUnityVersion);
                if (!string.IsNullOrEmpty(version))
                {
                    return version;
                }
            }
            return null;
        }

        internal string ScanForUnityVersion(string root)
        {
            try
            {
                string globalGameManagers = null, dataUnity3d = null;
                var bundles = new List<string>();
                var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0, MaxRecursionDepth = 8 };
                foreach (var file in Directory.EnumerateFiles(root, "*", options))
                {
                    var name = Path.GetFileName(file);
                    if (globalGameManagers == null && name.Equals("globalgamemanagers", StringComparison.OrdinalIgnoreCase))
                    {
                        globalGameManagers = file;
                        break;
                    }
                    if (dataUnity3d == null && name.Equals("data.unity3d", StringComparison.OrdinalIgnoreCase))
                    {
                        dataUnity3d = file;
                    }
                    else if (bundles.Count < 5 && (name.EndsWith(".bundle", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".unity3d", StringComparison.OrdinalIgnoreCase)))
                    {
                        bundles.Add(file);

                    }
                }

                var version = TryVersionFrom(globalGameManagers, dataUnity3d);
                if (version == null)
                {
                    foreach (var bundle in bundles)
                    {
                        version = TryExtractVersionFromBundle(bundle);
                        if (version != null)
                        {
                            break;
                        }

                    }
                }

                // The player's data folder above the bundles (StreamingAssets lives inside it)
                var parent = Directory.GetParent(root);
                for (var level = 0; version == null && parent != null && level < 4; level++, parent = parent.Parent)
                {
                    var candidates = new List<string> { parent.FullName };
                    candidates.AddRange(Directory.EnumerateDirectories(parent.FullName, "*_Data", new EnumerationOptions { IgnoreInaccessible = true }));
                    foreach (var dir in candidates)
                    {
                        version = TryVersionFrom(Path.Combine(dir, "globalgamemanagers"), Path.Combine(dir, "data.unity3d"));
                        if (version != null)
                        {
                            break;
                        }

                    }
                }

                if (version != null)
                {
                    Logger.Info($"Found Unity version {version} for files under {root}");

                }
                return version ?? "";
            }
            catch (Exception e)
            {
                Logger.Verbose($"Error looking for the Unity version near {root}: {e.Message}");
                return "";

            }
        }

        private string TryVersionFrom(string globalGameManagers, string dataUnity3d)
        {
            string version = null;
            if (globalGameManagers != null && File.Exists(globalGameManagers))
            {
                version = TryExtractVersionFromFile(globalGameManagers);
            }
            if (version == null && dataUnity3d != null && File.Exists(dataUnity3d))
            {
                version = TryExtractVersionFromBundle(dataUnity3d);
            }
            return version;
        }

        private string TryExtractVersionFromFile(string filePath)
        {
            try
            {
                using (var reader = new FileReader(filePath))
                {
                    if (reader.FileType == FileType.AssetsFile)
                    {
                        var tempFile = new SerializedFile(reader, this);
                        if (!tempFile.IsVersionStripped && IsUsableUnityVersion(tempFile.unityVersion))
                        {
                            return tempFile.unityVersion;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Logger.Verbose($"读取 {filePath} 时出错：{e.Message}");
            }
            return null;
        }

        private string TryExtractVersionFromBundle(string filePath)
        {
            try
            {
                using (var reader = new FileReader(filePath))
                {
                    if (reader.FileType == FileType.BundleFile)
                    {
                        string revision;
                        if (Game == null || !(Game.Type.IsBH3Group() || Game.Type.IsBH3PrePre()))
                        {
                            reader.Position = 0;
                            var probe = reader.ReadBytes(EndfieldBundleCodec.HeaderSize);
                            if (probe.Length == EndfieldBundleCodec.HeaderSize &&
                                EndfieldBundleCodec.LooksLikeRawBundle(probe, reader.BaseStream.Length))
                            {
                                // Raw Endfield bundles carry the engine revision in their CAB node.
                                reader.Position = 0;
                                revision = new BundleFile(reader, Game).m_Header.unityRevision;
                            }
                            else
                            {
                                // Only the header is needed: a BundleFile would decompress every block,
                                // and data.unity3d can hold the whole game.
                                reader.Position = 0;
                                reader.ReadStringToNull(20); // signature
                                reader.ReadUInt32();         // format version
                                reader.ReadStringToNull(20); // "5.x.x"
                                revision = reader.ReadStringToNull(64);
                            }
                        }
                        else
                        {
                            // These games encrypt the header
                            revision = new BundleFile(reader, Game).m_Header.unityRevision;
                        }
                        if (IsUsableUnityVersion(revision))
                        {
                            return revision;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Logger.Verbose($"读取 Bundle {filePath} 时出错：{e.Message}");
            }
            return null;
        }

        private void LoadFile(string fullName)
        {
            var reader = new FileReader(fullName);
            reader = reader.PreProcessing(Game);
            LoadFile(reader);
        }

        // fromZip: the file is an entry of a zip, so it has no folder on disk to look for its externals in
        private void LoadFile(FileReader reader, bool fromZip = false)
        {
            switch (reader.FileType)
            {
                case FileType.AssetsFile:
                    LoadAssetsFile(reader, fromZip);
                    break;
                case FileType.BundleFile:
                    LoadBundleFile(reader);
                    break;
                case FileType.WebFile:
                    LoadWebFile(reader);
                    break;
                case FileType.GZipFile:
                    LoadFile(DecompressGZip(reader), fromZip);
                    break;
                case FileType.BrotliFile:
                    LoadFile(DecompressBrotli(reader), fromZip);
                    break;
                case FileType.ZipFile:
                    LoadZipFile(reader);
                    break;
                case FileType.BlockFile:
                    LoadBlockFile(reader);
                    break;
                case FileType.BlkFile:
                    LoadBlkFile(reader);
                    break;
                case FileType.MhyFile:
                    LoadMhyFile(reader);
                    break;
                default:
                    // Not a file we load (.resS and other resources are opened by name later):
                    // close it now instead of holding the handle until the GC finds it
                    reader.Dispose();
                    break;
            }
        }

        private void LoadAssetsFile(FileReader reader, bool fromZip = false)
        {
            Logger.Info($"Loading {reader.FullPath}");

            var added = false;
            try
            {
                var assetsFile = new SerializedFile(reader, this);
                CheckStrippedVersion(assetsFile);

                lock (assetsFileListLock)
                {
                    added = AddOrReplaceAssetsFile(assetsFile, reader.FullPath);
                }

                // An entry's path is inside the zip, a folder that does not exist: searching it threw, and the catch
                // below closed the reader of a file already in the list. Other entries load with the zip itself.
                if (fromZip || !added)
                {
                    if (!added)
                    {
                        reader.Dispose();
                    }
                    return; // Don't process externals for a skipped duplicate
                }

                foreach (var sharedFile in assetsFile.m_Externals)
                {
                    Logger.Verbose($"{assetsFile.fileName} 需要外部文件 {sharedFile.fileName}，正在查找...");
                    var sharedFileName = sharedFile.fileName;

                    // Thread-safe check - TryAdd returns false if key already exists
                    if (importFilesHash.TryAdd(sharedFileName, 0))
                    {
                        var sharedFilePath = Path.Combine(Path.GetDirectoryName(reader.FullPath), sharedFileName);
                        if (!noexistFiles.ContainsKey(sharedFilePath))
                        {
                            if (!File.Exists(sharedFilePath))
                            {
                                var searchOptions = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0, MatchType = MatchType.Win32 };
                                // Prefer a real file over a loose copy inside an unpacked bundle folder
                                var findFiles = Directory.GetFiles(Path.GetDirectoryName(reader.FullPath), sharedFileName, searchOptions)
                                    .OrderBy(f => IsInsideUnpackedBundleFolder(f) ? 1 : 0)
                                    .ThenBy(f => f, StringComparer.OrdinalIgnoreCase)
                                    .ToArray();
                                if (findFiles.Length > 0)
                                {
                                    Logger.Verbose($"找到 {findFiles.Length} 个匹配文件，选择第一个 {findFiles[0]} !!");
                                    sharedFilePath = findFiles[0];
                                }
                            }
                            if (File.Exists(sharedFilePath))
                            {
                                lock (importFilesLock)
                                {
                                    RecordImportOrder(sharedFilePath);
                                    importFiles.Add(sharedFilePath);
                                }
                            }
                            else
                            {
                            Logger.Verbose("未找到任何内容，缓存到不存在文件以避免重复搜索 !!");
                                noexistFiles.TryAdd(sharedFilePath, 0);
                            }
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Logger.Error($"{Locale.T("Error while reading assets file ")}{reader.FullPath}", e);
                // 文件已进列表时绝不能关 reader：对象数据是在 ReadAssets 里从这个流上读的，
                // 提前 Dispose 会让它的所有对象报 ObjectDisposedException（Cannot access a closed file）。
                if (!added)
                {
                    reader.Dispose();
                }
            }
        }

        private void LoadAssetsFromMemory(FileReader reader, string originalPath, string unityVersion = null, long originalOffset = 0)
        {
            Logger.Verbose($"从 {originalPath} 加载资源文件 {reader.FileName}，版本 {unityVersion}，偏移 0x{originalOffset:X8}");

            try
            {
                var assetsFile = new SerializedFile(reader, this);
                assetsFile.originalPath = originalPath;
                assetsFile.offset = originalOffset;
                assetsFile.IsFromBundle = true; // Mark as loaded from bundle/archive
                if (!string.IsNullOrEmpty(unityVersion) && assetsFile.header.m_Version < SerializedFileFormatVersion.Unknown_7)
                {
                    assetsFile.SetVersion(unityVersion);
                }
                CheckStrippedVersion(assetsFile);

                lock (assetsFileListLock)
                {
                    AddOrReplaceAssetsFile(assetsFile, originalPath);

                }
            }
            catch (Exception e)
            {
                Logger.Error($"{Locale.T("Error while reading assets file ")}{reader.FullPath} 来自 {Path.GetFileName(originalPath)}", e);
                resourceFileReaders.TryAdd(reader.FileName, reader);
            }
        }

        private void LoadBundleFile(FileReader reader, string originalPath = null, long originalOffset = 0, bool log = true)
        {
            if (log)
            {
                Logger.Info(Locale.T("Loading ") + reader.FullPath);
            }
            try
            {
                var bundleFile = new BundleFile(reader, Game);

                // Priority 2: Extract Unity version from bundle header if available (thread-safe).
                // Stripped builds write "0.0.0" here: that is not a version.
                if (IsUsableUnityVersion(bundleFile.m_Header.unityRevision))

                {
                    lock (versionDetectionLock)
                    {
                        if (string.IsNullOrEmpty(detectedFolderVersion))
                        {
                            detectedFolderVersion = bundleFile.m_Header.unityRevision;
                            Logger.Info($"{Locale.T("Detected Unity version from bundle: ")}{detectedFolderVersion}");
                        }
                    }
                }

                foreach (var file in bundleFile.fileList)
                {
                    var dummyPath = Path.Combine(Path.GetDirectoryName(reader.FullPath), file.fileName);
                    var subReader = new FileReader(dummyPath, file.stream);
                    if (subReader.FileType == FileType.AssetsFile)
                    {
                        LoadAssetsFromMemory(subReader, originalPath ?? reader.FullPath, bundleFile.m_Header.unityRevision, originalOffset);
                    }
                    else
                    {
                        Logger.Verbose("缓存资源流");
                        resourceFileReaders.TryAdd(file.fileName, subReader); //TODO
                    }
                }
            }
            catch (InvalidCastException)
            {
                Logger.Error($"{Locale.T("Game type mismatch, Expected ")}{nameof(Mr0k)}{Locale.T(" but got ")}{Game.Name} ({Game.GetType().Name}){Locale.T(" !!(Game type mismatch)")}");
            }
            catch (Exception e)
            {
                var str = $"{Locale.T("Error while reading bundle file ")}{reader.FullPath}";
                if (originalPath != null)
                {
                    str += $" 来自 {Path.GetFileName(originalPath)}";
                }
                Logger.Error(str, e);
            }
            finally
            {
                reader.Dispose();
            }
        }

        private void LoadWebFile(FileReader reader)
        {
            Logger.Info(Locale.T("Loading ") + reader.FullPath);
            try
            {
                var webFile = new WebFile(reader);
                foreach (var file in webFile.fileList)
                {
                    var dummyPath = Path.Combine(Path.GetDirectoryName(reader.FullPath), file.fileName);
                    var subReader = new FileReader(dummyPath, file.stream);
                    switch (subReader.FileType)
                    {
                        case FileType.AssetsFile:
                            LoadAssetsFromMemory(subReader, reader.FullPath);
                            break;
                        case FileType.BundleFile:
                            LoadBundleFile(subReader, reader.FullPath);
                            break;
                        case FileType.WebFile:
                            LoadWebFile(subReader);
                            break;
                        case FileType.ResourceFile:
                            Logger.Verbose("缓存资源流");
                            resourceFileReaders.TryAdd(file.fileName, subReader); //TODO
                            break;
                    }
                }
            }
            catch (Exception e)
            {
                Logger.Error($"{Locale.T("Error while reading web file ")}{reader.FullPath}", e);
            }
            finally
            {
                reader.Dispose();
            }
        }

        private void LoadZipFile(FileReader reader)
        {
            Logger.Info(Locale.T("Loading ") + reader.FileName);
            try
            {
                using (ZipArchive archive = new ZipArchive(reader.BaseStream, ZipArchiveMode.Read))
                {
                    // Base paths stay in the zip's own form, with '/': built with Path.Combine they got '\' and
                    // GetEntry found no part of a split file in a folder (ported from AssetStudioMod 3481960)
                    var splitFiles = new List<string>();
                    Logger.Verbose("Register all files before parsing the assets so that the external references can be found and find split files");

                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        if (IsZipFolder(entry))
                        {
                            continue;
                        }
                        if (TryGetSplitBase(entry.FullName, out var basePath))
                        {
                            if (!splitFiles.Contains(basePath))
                            {
                                splitFiles.Add(basePath);
                                importFilesHash.TryAdd(Path.GetFileName(basePath), 0);
                            }
                        }
                        else
                        {
                            importFilesHash.TryAdd(entry.Name, 0);
                        }
                    }

                    Logger.Verbose("Merge split files and load the result");
                    foreach (var basePath in splitFiles)

                    {
                        try
                        {
                            var splitStream = new MemoryStream();
                            for (var i = 0; ; i++)
                            {
                                var entry = archive.GetEntry($"{basePath}.split{i}");
                                if (entry == null)
                                    break;
                                using (Stream entryStream = entry.Open())
                                {
                                    entryStream.CopyTo(splitStream);
                                }
                            }
                            splitStream.Position = 0;
                            var entryReader = new FileReader(ZipEntryPath(reader, basePath), splitStream);
                            entryReader = entryReader.PreProcessing(Game);
                            LoadZipEntry(entryReader, Path.GetFileName(basePath));
                        }
                        catch (Exception e)
                        {
                            Logger.Error($"{Locale.T("Error while reading zip split file ")}{basePath}", e);
                        }
                    }

                    Logger.Verbose("加载所有条目");
                    Logger.Verbose($"找到 {archive.Entries.Count} 个条目");
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        // The parts of a split file were loaded joined, above
                        if (IsZipFolder(entry) || TryGetSplitBase(entry.FullName, out _))
                        {
                            continue;
                        }
                        try
                        {
                            Logger.Verbose("Create a new stream to store the deflated stream in and keep the data for later extraction");
                            var streamReader = new MemoryStream();

                            using (Stream entryStream = entry.Open())
                            {
                                entryStream.CopyTo(streamReader);
                            }
                            streamReader.Position = 0;

                            var entryReader = new FileReader(ZipEntryPath(reader, entry.FullName), streamReader);
                            entryReader = entryReader.PreProcessing(Game);
                            LoadZipEntry(entryReader, entry.Name);

                        }
                        catch (Exception e)
                        {
                            Logger.Error($"{Locale.T("Error while reading zip entry ")}{entry.FullName}", e);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Logger.Error($"{Locale.T("Error while reading zip file ")}{reader.FileName}", e);
            }
            finally
            {
                reader.Dispose();
            }
        }

        // A resource file (.resS, .resource) in a zip has no file on disk to open later: its reader stays open for
        // the textures, sounds and videos that read from it. LoadFile closes resource files, and that happened before
        // they were cached, so every resource in a zip was lost (ported from AssetStudioMod 3481960).
        private void LoadZipEntry(FileReader entryReader, string name)
        {
            if (entryReader.FileType == FileType.ResourceFile)
            {
                Logger.Verbose("Caching resource file");
                entryReader.Position = 0;
                if (!resourceFileReaders.TryAdd(name, entryReader))
                {
                    entryReader.Dispose();
                }
                return;
            }
            LoadFile(entryReader, fromZip: true);
        }

        // Where a zip entry seems to be: inside a folder named like the zip, next to it
        private static string ZipEntryPath(FileReader zipReader, string entryPath) =>
            Path.Combine(Path.GetDirectoryName(zipReader.FullPath), zipReader.FileName, entryPath);

        private static bool IsZipFolder(ZipArchiveEntry entry) => string.IsNullOrEmpty(entry.Name);

        // "path/name.split0" -> "path/name"
        internal static bool TryGetSplitBase(string entryPath, out string basePath)
        {
            var match = splitPartRegex.Match(entryPath);
            basePath = match.Success ? match.Groups[1].Value : null;
            return match.Success;
        }

        private static readonly Regex splitPartRegex = new Regex(@"^(.+)\.split\d+$", RegexOptions.CultureInvariant);
        private void LoadBlockFile(FileReader reader)
        {
            Logger.Info(Locale.T("Loading ") + reader.FullPath);
            try
            {
                using var stream = new OffsetStream(reader.BaseStream, 0);
                foreach (var offset in stream.GetOffsets(reader.FullPath))
                {
                    var name = offset.ToString("X8");
                    Logger.Info($"{Locale.T("Loading Block ")}{name}");

                    var dummyPath = Path.Combine(Path.GetDirectoryName(reader.FullPath), name);
                    var subReader = new FileReader(dummyPath, stream, true);
                    switch (subReader.FileType)
                    {
                        case FileType.ENCRFile:
                        case FileType.BundleFile:
                            LoadBundleFile(subReader, reader.FullPath, offset, false);
                            break;
                        case FileType.BlbFile:
                            LoadBlbFile(subReader, reader.FullPath, offset, false);
                            break;
                        case FileType.MhyFile:
                            LoadMhyFile(subReader, reader.FullPath, offset, false);
                            break;
                    }
                }
            }
            catch (Exception e)
            {
                Logger.Error($"{Locale.T("Error while reading block file ")}{reader.FileName}", e);
            }
            finally
            {
                reader.Dispose();
            }
        }
        private void LoadBlkFile(FileReader reader)
        {
            Logger.Info(Locale.T("Loading ") + reader.FullPath);
            try
            {
                using var stream = BlkUtils.Decrypt(reader, (Blk)Game);
                foreach (var offset in stream.GetOffsets(reader.FullPath))
                {
                    var name = offset.ToString("X8");
                    Logger.Info($"{Locale.T("Loading Block ")}{name}");

                    var dummyPath = Path.Combine(Path.GetDirectoryName(reader.FullPath), name);
                    var subReader = new FileReader(dummyPath, stream, true);
                    switch (subReader.FileType)
                    {
                        case FileType.BundleFile:
                            LoadBundleFile(subReader, reader.FullPath, offset, false);
                            break;
                        case FileType.MhyFile:
                            LoadMhyFile(subReader, reader.FullPath, offset, false);
                            break;
                    }
                }
            }
            catch (InvalidCastException)
            {
                Logger.Error($"{Locale.T("Game type mismatch, Expected ")}{nameof(Blk)}{Locale.T(" but got ")}{Game.Name} ({Game.GetType().Name}){Locale.T(" !!(Game type mismatch)")}");
            }
            catch (Exception e)
            {
                Logger.Error($"{Locale.T("Error while reading blk file ")}{reader.FileName}", e);
            }
            finally
            {
                reader.Dispose();
            }
        }
        private void LoadMhyFile(FileReader reader, string originalPath = null, long originalOffset = 0, bool log = true)
        {
            if (log)
            {
                Logger.Info(Locale.T("Loading ") + reader.FullPath);
            }
            try
            {
                var mhyFile = new MhyFile(reader, (Mhy)Game);
                Logger.Verbose($"mhy 总大小：{mhyFile.m_Header.size:X8}");
                foreach (var file in mhyFile.fileList)
                {
                    var dummyPath = Path.Combine(Path.GetDirectoryName(reader.FullPath), file.fileName);
                    var cabReader = new FileReader(dummyPath, file.stream);
                    if (cabReader.FileType == FileType.AssetsFile)
                    {
                        LoadAssetsFromMemory(cabReader, originalPath ?? reader.FullPath, mhyFile.m_Header.unityRevision, originalOffset);
                    }
                    else
                    {
                        Logger.Verbose("缓存资源流");
                        resourceFileReaders.TryAdd(file.fileName, cabReader); //TODO
                    }
                }
            }
            catch (InvalidCastException)
            {
                Logger.Error($"{Locale.T("Game type mismatch, Expected ")}{nameof(Mhy)}{Locale.T(" but got ")}{Game.Name} ({Game.GetType().Name}){Locale.T(" !!(Game type mismatch)")}");
            }
            catch (Exception e)
            {
                var str = $"{Locale.T("Error while reading mhy file ")}{reader.FullPath}";
                if (originalPath != null)
                {
                    str += $" 来自 {Path.GetFileName(originalPath)}";
                }
                Logger.Error(str, e);
            }
            finally
            {
                reader.Dispose();
            }
        }

        private void LoadBlbFile(FileReader reader, string originalPath = null, long originalOffset = 0, bool log = true)
        {
            if (log)
            {
                Logger.Info(Locale.T("Loading ") + reader.FullPath);
            }
            try
            {
                var blbFile = new BlbFile(reader, reader.FullPath);
                foreach (var file in blbFile.fileList)
                {
                    var dummyPath = Path.Combine(Path.GetDirectoryName(reader.FullPath), file.fileName);
                    var cabReader = new FileReader(dummyPath, file.stream);
                    if (cabReader.FileType == FileType.AssetsFile)
                    {
                        LoadAssetsFromMemory(cabReader, originalPath ?? reader.FullPath, blbFile.m_Header.unityRevision, originalOffset);
                    }
                    else
                    {
                        Logger.Verbose("缓存资源流");
                        resourceFileReaders.TryAdd(file.fileName, cabReader); //TODO
                    }
                }
            }
            catch (Exception e)
            {
                var str = $"{Locale.T("Error while reading Blb file ")}{reader.FullPath}";
                if (originalPath != null)
                {
                    str += $" 来自 {Path.GetFileName(originalPath)}";
                }
                Logger.Error(str, e);
            }
            finally
            {
                reader.Dispose();
            }
        }

        // Lock for version prompting - ensures only one thread prompts user
        private readonly object versionPromptLock = new object();
        private bool versionPrompted = false;

        public void CheckStrippedVersion(SerializedFile assetsFile)
        {
            if (assetsFile.IsVersionStripped && string.IsNullOrEmpty(SpecifyUnityVersion))
            {
                // Priority 1 & 3: Use detected folder version or DefaultVersion as fallback
                string version;
                lock (versionDetectionLock)
                {
                    // Nothing seen while loading so far: look near the loaded files once
                    if (string.IsNullOrEmpty(detectedFolderVersion))
                    {
                        detectedFolderVersion = FindUnityVersionNearLoad();
                    }
                    version = detectedFolderVersion;
                }

                if (!string.IsNullOrEmpty(version))
                {
                    Logger.Info($"{Locale.T("Using detected Unity version for ")}{assetsFile.fileName}：{version}");
                    assetsFile.SetVersion(version);
                    return;
                }
                else if (!string.IsNullOrEmpty(DefaultVersion))
                {
                    Logger.Info($"{Locale.T("Using default Unity version for ")}{assetsFile.fileName}：{DefaultVersion}");
                    assetsFile.SetVersion(DefaultVersion);
                    return;
                }

                // Try to prompt user for version if event is subscribed (thread-safe)
                if (OnVersionPrompt != null)
                {
                    lock (versionPromptLock)
                    {
                        // Check again if another thread already got the version
                        if (!string.IsNullOrEmpty(SpecifyUnityVersion))
                        {
                            assetsFile.SetVersion(SpecifyUnityVersion);
                            return;
                        }

                        // Only prompt once
                        if (!versionPrompted)
                        {
                            versionPrompted = true;
                            var eventArgs = new VersionPromptEventArgs
                            {
                                FileName = assetsFile.fileName
                            };
                            OnVersionPrompt(this, eventArgs);

                            if (!eventArgs.Cancelled && !string.IsNullOrEmpty(eventArgs.UserProvidedVersion))
                            {
                                SpecifyUnityVersion = eventArgs.UserProvidedVersion;
                                assetsFile.SetVersion(eventArgs.UserProvidedVersion);
                                return;
                            }
                        }
                        else if (!string.IsNullOrEmpty(SpecifyUnityVersion))
                        {
                            assetsFile.SetVersion(SpecifyUnityVersion);
                            return;
                        }
                    }
                }

                throw new Exception("The Unity version has been stripped from this file and none was found near it (globalgamemanagers, data.unity3d). " +
                    "Set it with --unity_version (CLI) or Options > Specify Unity version (GUI); the game's UnityPlayer.dll / libunity.so file version is the one to use.");

            }
            if (!string.IsNullOrEmpty(SpecifyUnityVersion))
            {
                assetsFile.SetVersion(SpecifyUnityVersion);
            }
        }

        public void Clear()
        {
            Logger.Verbose("正在清理...");

            foreach (var assetsFile in assetsFileList)
            {
                assetsFile.Objects.Clear();
                assetsFile.reader.Close();
            }
            assetsFileList.Clear();

            foreach (var resourceFileReader in resourceFileReaders)
            {
                resourceFileReader.Value.Close();
            }
            resourceFileReaders.Clear();
            sharedSubTrees.Clear();

            assetsFileIndexCache.Clear();

            // Reset parallel loading state
            versionPrompted = false;
            detectedFolderVersion = null;
            // folderVersionCache stays: the same folders keep the same version
            importOrder.Clear();
            nextImportOrder = 0;
            lock (assetsFileListLock)
            {
                assetsFileIndexByName.Clear();
            }

            tokenSource.Dispose();
            tokenSource = new CancellationTokenSource();

            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        private void ReadAssets()
        {
            Logger.Info(Locale.T("Read assets..."));

            var progressCount = assetsFileList.Sum(x => x.m_Objects.Count);
            int i = 0;
            Progress.Reset();
            foreach (var assetsFile in assetsFileList)
            {
                foreach (var objectInfo in assetsFile.m_Objects)
                {
                    if (tokenSource.IsCancellationRequested)
                    {
                        Logger.Info(Locale.T("Reading assets has been cancelled !!"));
                        return;
                    }
                    var objectReader = new ObjectReader(assetsFile.reader, assetsFile, objectInfo, Game);

                    Object obj;
                    try
                    {
                        obj = ReadObject(objectReader);
                    }
                    catch (Exception e)
                    {
                        // 内置类的字段布局与文件不一致（例如 HyperGryph 改过字段顺序 / 新增字段）：改用文件内嵌的
                        // typetree 兜底解析；typetree 缺失或也读不了时降级为警告并列出对象，不让单个对象拖垮加载。
                        obj = ReadObjectFromTypeTree(objectReader, e);
                        if (obj == null)
                        {
                            var sb = new StringBuilder();
                            sb.AppendLine(Locale.T("Unable to load object"))
                                .AppendLine($"Assets {assetsFile.fileName}")
                                .AppendLine($"Path {assetsFile.originalPath}")
                                .AppendLine($"Type {objectReader.type}")
                                .AppendLine($"PathID {objectInfo.m_PathID}")
                                .Append(e);
                            Logger.Error(sb.ToString());
                            Progress.Report(++i, progressCount);
                            continue;
                        }
                    }
                    assetsFile.AddObject(obj);

                    Progress.Report(++i, progressCount);
                }
            }
        }

        private static Object ReadObject(ObjectReader objectReader)
        {
            return objectReader.type switch
            {
                ClassIDType.Animation when ClassIDType.Animation.CanParse() => new Animation(objectReader),
                ClassIDType.AnimationClip when ClassIDType.AnimationClip.CanParse() => new AnimationClip(objectReader),
                ClassIDType.Animator when ClassIDType.Animator.CanParse() => new Animator(objectReader),
                ClassIDType.AnimatorController when ClassIDType.AnimatorController.CanParse() => new AnimatorController(objectReader),
                ClassIDType.AnimatorOverrideController when ClassIDType.AnimatorOverrideController.CanParse() => new AnimatorOverrideController(objectReader),
                ClassIDType.AssetBundle when ClassIDType.AssetBundle.CanParse() => new AssetBundle(objectReader),
                ClassIDType.AudioClip when ClassIDType.AudioClip.CanParse() => new AudioClip(objectReader),
                ClassIDType.Avatar when ClassIDType.Avatar.CanParse() => new Avatar(objectReader),
                ClassIDType.Font when ClassIDType.Font.CanParse() => new Font(objectReader),
                ClassIDType.GameObject when ClassIDType.GameObject.CanParse() => new GameObject(objectReader),
                ClassIDType.IndexObject when ClassIDType.IndexObject.CanParse() => new IndexObject(objectReader),
                ClassIDType.Material when ClassIDType.Material.CanParse() => new Material(objectReader),
                ClassIDType.Mesh when ClassIDType.Mesh.CanParse() => new Mesh(objectReader),
                ClassIDType.MeshFilter when ClassIDType.MeshFilter.CanParse() => new MeshFilter(objectReader),
                ClassIDType.MeshRenderer when ClassIDType.MeshRenderer.CanParse() => MeshRenderer.Read(objectReader),
                ClassIDType.MiHoYoBinData when ClassIDType.MiHoYoBinData.CanParse() => new MiHoYoBinData(objectReader),
                ClassIDType.MonoBehaviour when ClassIDType.MonoBehaviour.CanParse() => new MonoBehaviour(objectReader),
                ClassIDType.MonoScript when ClassIDType.MonoScript.CanParse() => new MonoScript(objectReader),
                ClassIDType.MovieTexture when ClassIDType.MovieTexture.CanParse() => new MovieTexture(objectReader),
                ClassIDType.PlayerSettings when ClassIDType.PlayerSettings.CanParse() => new PlayerSettings(objectReader),
                ClassIDType.RectTransform when ClassIDType.RectTransform.CanParse() => new RectTransform(objectReader),
                // HG 给 Shader 换了序列化布局（见 IsHgModifiedShader）：内置类按错位数据会跑几十秒的垃圾循环，
                // 直接走 typetree 兜底（typetree 是权威，m_ParsedForm 能完整读出）。
                ClassIDType.Shader when ClassIDType.Shader.CanParse() && !IsHgModifiedShader(objectReader) => new Shader(objectReader),
                ClassIDType.Shader when ClassIDType.Shader.CanParse() => ReadObjectByTypeTree(objectReader),
                // 没有内置类的类型：有 typetree 时也按 typetree 读出字段（能拿到 m_Name 和 Dump 内容）
                ClassIDType.ShaderVariantCollection when ClassIDType.ShaderVariantCollection.CanParse() => ReadObjectByTypeTree(objectReader),
                ClassIDType.SkinnedMeshRenderer when ClassIDType.SkinnedMeshRenderer.CanParse() => SkinnedMeshRenderer.Read(objectReader),
                ClassIDType.Sprite when ClassIDType.Sprite.CanParse() => new Sprite(objectReader),
                ClassIDType.SpriteAtlas when ClassIDType.SpriteAtlas.CanParse() => new SpriteAtlas(objectReader),
                ClassIDType.TextAsset when ClassIDType.TextAsset.CanParse() => new TextAsset(objectReader),
                ClassIDType.Texture2D when ClassIDType.Texture2D.CanParse() => new Texture2D(objectReader),
                ClassIDType.Texture2DArray when ClassIDType.Texture2DArray.CanParse() => new Texture2DArray(objectReader),
                ClassIDType.Transform when ClassIDType.Transform.CanParse() => new Transform(objectReader),
                ClassIDType.VideoClip when ClassIDType.VideoClip.CanParse() => new VideoClip(objectReader),
                ClassIDType.ResourceManager when ClassIDType.ResourceManager.CanParse() => new ResourceManager(objectReader),
                _ => new Object(objectReader),
            };
        }

        /// <summary>
        /// HG（HyperGryph）修订过的 Shader 序列化布局：SerializedShader 的 m_KeywordNames 与 m_KeywordFlags 之间多
        /// m_DifferentMaterialCbKeywordNames；根上 m_ParsedForm 之后多 m_EnableShaderLODStreaming 与 subShaderBlobs，
        /// 且尾部 blob 不在对象数据里。内置 Shader 类在这些对象上会按错位数据跑几十秒的垃圾循环才抛异常。
        /// </summary>
        private static bool IsHgModifiedShader(ObjectReader objectReader)
        {
            var type = objectReader.serializedType?.m_Type;
            return type != null
                && (type.HasNode("m_DifferentMaterialCbKeywordNames")
                    || type.HasNode("subShaderBlobs")
                    || type.HasNode("m_EnableShaderLODStreaming"));
        }

        /// <summary>
        /// 内置类解析抛异常后的兜底：按对象所在 SerializedFile 自带的 typetree 读字段，得到 TypeTreeObject。
        /// 没有 typetree（m_EnableTypeTree=0 / 该类型没有 typetree）时返回 null，调用方按原来的方式报错。
        /// typetree 读出来与对象数据不一致（typetree 也描述不了 HG 的自定义布局）时保留已读字段并标记为部分解析。
        /// </summary>
        private static Object ReadObjectFromTypeTree(ObjectReader objectReader, Exception builtinError)
        {
            var m_Type = objectReader.serializedType?.m_Type;
            var what = $"{objectReader.assetsFile.fileName} 的 {objectReader.type} (PathID {objectReader.m_PathID})";
            if (m_Type?.m_Nodes == null || m_Type.m_Nodes.Count == 0)
            {
                Logger.Warning($"{what}：内置类解析失败（{builtinError.GetType().Name}: {builtinError.Message}），且该 SerializedType 没有 typetree，无法兜底解析");
                return null;
            }

            try
            {
                var values = TypeTreeHelper.ReadType(m_Type, objectReader, out var complete);
                var bytesRead = objectReader.Position - objectReader.byteStart;
                var partial = !complete || bytesRead != objectReader.byteSize;
                if (partial)
                {
                    Logger.Warning($"{what}：内置类解析失败（{builtinError.GetType().Name}: {builtinError.Message}），改用内嵌 typetree 兜底解析；typetree 与对象数据不完全一致，读到 {bytesRead}/{objectReader.byteSize} 字节后错位，保留错位前的字段");
                }
                else
                {
                    // 完整兜底成功属于常态（HG 修改类布局的对象大量存在），降为 Verbose 避免批量加载刷屏；
                    // partial（错位）与兜底失败才保留 Warning。
                    Logger.Verbose($"{what}：内置类解析失败（{builtinError.GetType().Name}: {builtinError.Message}），已改用内嵌 typetree 兜底解析（{values?.Count ?? 0} 个字段）");
                }
                return new TypeTreeObject(objectReader, values, builtinError.ToString(), partial, bytesRead);
            }
            catch (Exception e)
            {
                Logger.Warning($"{what}：内置类解析失败（{builtinError.GetType().Name}: {builtinError.Message}），内嵌 typetree 兜底解析也失败（{e.GetType().Name}: {e.Message}）；对象仍列出并标记为解析失败");
                return new TypeTreeObject(objectReader, null, builtinError + "\r\n" + e);
            }
        }

        // 没有内置类的类型：按 typetree 读字段。没有 typetree 或读取失败时退回普通 Object（不解析字段）。
        private static Object ReadObjectByTypeTree(ObjectReader objectReader)
        {
            var m_Type = objectReader.serializedType?.m_Type;
            if (m_Type?.m_Nodes == null || m_Type.m_Nodes.Count == 0)
            {
                return new Object(objectReader);
            }
            try
            {
                var values = TypeTreeHelper.ReadType(m_Type, objectReader, out var complete);
                var bytesRead = objectReader.Position - objectReader.byteStart;
                return new TypeTreeObject(objectReader, values, null, !complete || bytesRead != objectReader.byteSize, bytesRead);
            }
            catch (Exception e)
            {
                Logger.Warning($"{objectReader.assetsFile.fileName} 的 {objectReader.type} (PathID {objectReader.m_PathID})：typetree 读取失败（{e.GetType().Name}: {e.Message}）");
                return new TypeTreeObject(objectReader, null, e.ToString());
            }
        }

        private void ProcessAssets()
        {
            Logger.Info(Locale.T("Process Assets..."));

            foreach (var assetsFile in assetsFileList)
            {
                foreach (var obj in assetsFile.Objects)
                {
                    if (tokenSource.IsCancellationRequested)
                    {
                        Logger.Info(Locale.T("Processing assets has been cancelled !!"));
                        return;
                    }
                    if (obj is GameObject m_GameObject)
                    {
                        Logger.Verbose($"文件 {m_GameObject.assetsFile.fileName} 中的 GameObject (PathID {m_GameObject.m_PathID}) 有 {m_GameObject.m_Components.Count} 个组件，正在获取...");
                        foreach (var pptr in m_GameObject.m_Components)
                        {
                            if (pptr.TryGet(out var m_Component))
                            {
                                switch (m_Component)
                                {
                                    case Transform m_Transform:
                                        Logger.Verbose($"已获取 Transform 组件 (PathID {m_Transform.m_PathID})，文件 {m_Transform.assetsFile.fileName}，分配到 GameObject 组件...");
                                        m_GameObject.m_Transform = m_Transform;
                                        break;
                                    case MeshRenderer m_MeshRenderer:
                                        Logger.Verbose($"已获取 MeshRenderer 组件 (PathID {m_MeshRenderer.m_PathID})，文件 {m_MeshRenderer.assetsFile.fileName}，分配到 GameObject 组件...");
                                        m_GameObject.m_MeshRenderer = m_MeshRenderer;
                                        break;
                                    case MeshFilter m_MeshFilter:
                                        Logger.Verbose($"已获取 MeshFilter 组件 (PathID {m_MeshFilter.m_PathID})，文件 {m_MeshFilter.assetsFile.fileName}，分配到 GameObject 组件...");
                                        m_GameObject.m_MeshFilter = m_MeshFilter;
                                        break;
                                    case SkinnedMeshRenderer m_SkinnedMeshRenderer:
                                        Logger.Verbose($"已获取 SkinnedMeshRenderer 组件 (PathID {m_SkinnedMeshRenderer.m_PathID})，文件 {m_SkinnedMeshRenderer.assetsFile.fileName}，分配到 GameObject 组件...");
                                        m_GameObject.m_SkinnedMeshRenderer = m_SkinnedMeshRenderer;
                                        break;
                                    case Animator m_Animator:
                                        Logger.Verbose($"已获取 Animator 组件 (PathID {m_Animator.m_PathID})，文件 {m_Animator.assetsFile.fileName}，分配到 GameObject 组件...");
                                        m_GameObject.m_Animator = m_Animator;
                                        break;
                                    case Animation m_Animation:
                                        Logger.Verbose($"已获取 Animation 组件 (PathID {m_Animation.m_PathID})，文件 {m_Animation.assetsFile.fileName}，分配到 GameObject 组件...");
                                        m_GameObject.m_Animation = m_Animation;
                                        break;
                                }
                            }
                        }
                    }
                    else if (obj is SpriteAtlas m_SpriteAtlas)
                    {
                        LinkPackedSprites(m_SpriteAtlas);

                    }
                }
            }
        }

        // Points each sprite the atlas packs at the atlas, when the sprite names none, a variant, or an atlas that is
        // not loaded. A missing atlas used to throw here and end the whole load (ported from AssetStudioMod 45bf925 and
        // d52f192): the atlas that packs the sprite holds its render data, so it is the one to use.
        internal static void LinkPackedSprites(SpriteAtlas m_SpriteAtlas)
        {
            if (m_SpriteAtlas.m_RenderDataMap.Count == 0)
            {
                return;
            }
            Logger.Verbose($"SpriteAtlas with {m_SpriteAtlas.m_PathID} in file {m_SpriteAtlas.assetsFile.fileName} has {m_SpriteAtlas.m_PackedSprites.Count} packed sprites, Attempting to fetch them...");
            foreach (var m_PackedSprite in m_SpriteAtlas.m_PackedSprites)
            {
                if (!m_PackedSprite.TryGet(out var m_Sprite))
                {
                    continue;
                }
                if (m_Sprite.m_SpriteAtlas.IsNull)
                {
                    Logger.Verbose($"Fetched Sprite with {m_Sprite.m_PathID} in file {m_Sprite.assetsFile.fileName}, assigning to parent SpriteAtlas...");
                    m_Sprite.m_SpriteAtlas.Set(m_SpriteAtlas);
                }
                else if (m_Sprite.m_SpriteAtlas.TryGet(out var m_SpriteAtlasOld))
                {
                    if (m_SpriteAtlasOld.m_IsVariant)
                    {
                        Logger.Verbose($"Fetched Sprite with {m_Sprite.m_PathID} in file {m_Sprite.assetsFile.fileName} has a variant of the original SpriteAtlas, assigning it to the parent SpriteAtlas instead...");
                        m_Sprite.m_SpriteAtlas.Set(m_SpriteAtlas);
                    }
                }
                else
                {
                    Logger.Debug($"Sprite \"{m_Sprite.m_Name}\": its SpriteAtlas (PathID {m_Sprite.m_SpriteAtlas.m_PathID}) is not loaded, using the atlas that packs it (PathID {m_SpriteAtlas.m_PathID})");
                    m_Sprite.m_SpriteAtlas.Set(m_SpriteAtlas);
                }
            }
        }
    }
}
