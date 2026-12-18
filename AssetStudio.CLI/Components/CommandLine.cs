using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.CommandLine;
using System.CommandLine.Binding;
using System.CommandLine.Parsing;
using System.Text.RegularExpressions;
using System.Collections.Generic;

namespace AssetStudio.CLI
{
    public static class CommandLine
    {
        /// <returns>The process exit code: 0 on success, non-zero when the arguments do not parse or the run fails.</returns>
        public static int Init(string[] args)
        {
            var rootCommand = RegisterOptions();
            return rootCommand.Invoke(args);
        }
        public static RootCommand RegisterOptions()
        {
            var optionsBinder = new OptionsBinder();
            var rootCommand = new RootCommand()
            {
                optionsBinder.Silent,
                optionsBinder.LoggerFlags,
                optionsBinder.TypeFilter,
                optionsBinder.NameFilter,
                optionsBinder.ContainerFilter,
                optionsBinder.ExcludeNameFilter,
                optionsBinder.ExcludeContainerFilter,
                optionsBinder.PathIDFilter,
                optionsBinder.GameName,
                optionsBinder.KeyIndex,
                optionsBinder.MapOp,
                optionsBinder.MapType,
                optionsBinder.MapName,
                optionsBinder.UnityVersion,
                optionsBinder.GroupAssetsType,
                optionsBinder.StripPrefix,
                optionsBinder.AssetExportType,
                optionsBinder.ImageFormat,
                optionsBinder.FileNameFormat,
                optionsBinder.Key,
                optionsBinder.AIFile,
                optionsBinder.DummyDllFolder,
                optionsBinder.AllowDuplicates,
                optionsBinder.Overwrite,
                optionsBinder.DropAlpha,
                optionsBinder.RawResourceData,
                optionsBinder.RawByteArray,
                optionsBinder.NoAlphaMask,
                optionsBinder.KeepSpriteSize,
                optionsBinder.UnpackNormalMaps,
                optionsBinder.MaxExportTasks,
                optionsBinder.Extract,
                optionsBinder.Input,
                optionsBinder.Output
            };

            rootCommand.SetHandler(context => context.ExitCode = Program.Run(optionsBinder.Bind(context.BindingContext)));

            return rootCommand;
        }
    }
    public class Options
    {
        public bool Silent { get; set; }
        public LoggerEvent[] LoggerFlags { get; set; }
        public string[] TypeFilter { get; set; }
        public Regex[] NameFilter { get; set; }
        public Regex[] ContainerFilter { get; set; }
        public Regex[] ExcludeNameFilter { get; set; }
        public Regex[] ExcludeContainerFilter { get; set; }
        public long[] PathIDFilter { get; set; }
        public string GameName { get; set; }
        public int KeyIndex { get; set; }
        public MapOpType MapOp { get; set; }
        public ExportListType MapType { get; set; }
        public string MapName { get; set; }
        public string UnityVersion { get; set; }
        public AssetGroupOption GroupAssetsType { get; set; }
        public string StripPrefix { get; set; }
        public ExportType AssetExportType { get; set; }
        public ImageFormat ImageFormat { get; set; }
        public FileNameFormat FileNameFormat { get; set; }
        public byte Key { get; set; }
        public FileInfo AIFile { get; set; }
        public DirectoryInfo DummyDllFolder { get; set; }
        public bool AllowDuplicates { get; set; }
        public bool Overwrite { get; set; }
        public bool DropAlpha { get; set; }
        public bool RawResourceData { get; set; }
        public bool RawByteArray { get; set; }
        public bool NoAlphaMask { get; set; }
        public bool KeepSpriteSize { get; set; }
        public bool UnpackNormalMaps { get; set; }
        public int MaxExportTasks { get; set; }
        public bool Extract { get; set; }
        public FileInfo Input { get; set; }
        public DirectoryInfo Output { get; set; }
    }

    public class OptionsBinder : BinderBase<Options>
    {
        public readonly Option<bool> Silent;
        public readonly Option<LoggerEvent[]> LoggerFlags;
        public readonly Option<string[]> TypeFilter;
        public readonly Option<Regex[]> NameFilter;
        public readonly Option<Regex[]> ContainerFilter;
        public readonly Option<Regex[]> ExcludeNameFilter;
        public readonly Option<Regex[]> ExcludeContainerFilter;
        public readonly Option<long[]> PathIDFilter;
        public readonly Option<string> GameName;
        public readonly Option<int> KeyIndex;
        public readonly Option<MapOpType> MapOp;
        public readonly Option<ExportListType> MapType;
        public readonly Option<string> MapName;
        public readonly Option<string> UnityVersion;
        public readonly Option<AssetGroupOption> GroupAssetsType;
        public readonly Option<string> StripPrefix;
        public readonly Option<ExportType> AssetExportType;
        public readonly Option<ImageFormat> ImageFormat;
        public readonly Option<FileNameFormat> FileNameFormat;
        public readonly Option<byte> Key;
        public readonly Option<FileInfo> AIFile;
        public readonly Option<DirectoryInfo> DummyDllFolder;
        public readonly Option<bool> AllowDuplicates;
        public readonly Option<bool> Overwrite;
        public readonly Option<bool> DropAlpha;
        public readonly Option<bool> RawResourceData;
        public readonly Option<bool> RawByteArray;
        public readonly Option<bool> NoAlphaMask;
        public readonly Option<bool> KeepSpriteSize;
        public readonly Option<bool> UnpackNormalMaps;
        public readonly Option<int> MaxExportTasks;
        public readonly Option<bool> Extract;
        public readonly Argument<FileInfo> Input;
        public readonly Argument<DirectoryInfo> Output;

        public OptionsBinder()
        {
            Silent = new Option<bool>("--silent", "隐藏日志消息。");
            LoggerFlags = new Option<LoggerEvent[]>("--logger_flags", ParseLoggerFlags, false, "要显示的日志事件，可给多个值或用 ','/'|' 连接。") { AllowMultipleArgumentsPerToken = true, ArgumentHelpName = "详细,调试,信息,警告,错误,全部" };
            TypeFilter = new Option<string[]>("--types", "指定 Unity 类类型") { AllowMultipleArgumentsPerToken = true, ArgumentHelpName = "Texture2D|Shader:解析|Sprite:全部|等等.." };
            NameFilter = new Option<Regex[]>("--names", ParseRegexFilters, false, "名称正则筛选，忽略大小写，任意位置匹配。每个值是一条正则，或一行一条正则的文件。")
            { AllowMultipleArgumentsPerToken = true };
            ContainerFilter = new Option<Regex[]>("--containers", ParseRegexFilters, false, "容器正则筛选，忽略大小写，任意位置匹配。每个值是一条正则，或一行一条正则的文件。")
            { AllowMultipleArgumentsPerToken = true };
            ExcludeNameFilter = new Option<Regex[]>("--exclude_names", ParseRegexFilters, false, "排除名称匹配这些正则的资源，取法同 --names。")
            { AllowMultipleArgumentsPerToken = true };
            ExcludeContainerFilter = new Option<Regex[]>("--exclude_containers", ParseRegexFilters, false, "排除容器匹配这些正则的资源，取法同 --containers。")
            { AllowMultipleArgumentsPerToken = true };
            PathIDFilter = new Option<long[]>("--path_ids", ParsePathIDs, false, "只导出 PathID 精确匹配的资源。可给多个值或用 ',' 连接，也可以是每行一个 PathID 的文件。")
            { AllowMultipleArgumentsPerToken = true, ArgumentHelpName = "path_ids" };
            StripPrefix = new Option<string>("--strip_prefix", "With --group_assets ByContainer, leave this start off each container's folders: \"assets/art\" puts assets/art/cards/x.png in cards. '/' and '\\' are alike and case is ignored. A container that does not start with it keeps its whole path.")
            { ArgumentHelpName = "prefix" };
            FileNameFormat = new Option<FileNameFormat>("--filename_format", "导出文件名：资源名、资源名+PathID（\"name @123\"）或仅 PathID。");
            MaxExportTasks = new Option<int>("--max_export_tasks", "一次并发导出的资源数。0 为每 CPU 核一个。")
            { ArgumentHelpName = "数量" };
            Extract = new Option<bool>("--extract", "只解包输入的 bundle（及 web、blk、block 文件）到输出目录，各自放进 <file>_unpacked 文件夹。不导出资源，筛选条件不生效。");
            GameName = new Option<string>("--game", $"指定游戏。") { IsRequired = true };
            KeyIndex = new Option<int>("--key_index", "指定密钥索引。") { ArgumentHelpName = UnityCNManager.ToString() };
            MapOp = new Option<MapOpType>("--map_op", "指定要构建的映射。");
            MapType = new Option<ExportListType>("--map_type", "资源映射输出类型。");
            MapName = new Option<string>("--map_name", () => "assets_map", "指定资源映射文件名。");
            UnityVersion = new Option<string>("--unity_version", "指定 Unity 版本。");
            GroupAssetsType = new Option<AssetGroupOption>("--group_assets", "指定导出资源的分组方式。");
            AssetExportType = new Option<ExportType>("--export_type", "指定资源的导出方式。");
            ImageFormat = new Option<ImageFormat>("--image_format", "指定 Texture2D/Sprite 的纹理导出格式（Png、Jpeg、Bmp、Tga、Webp）。Webp 无损；模型纹理保持 Png。");
            AIFile = new Option<FileInfo>("--ai_file", "指定 asset_index json 文件路径（用于恢复 GI 容器）。").LegalFilePathsOnly();
            DummyDllFolder = new Option<DirectoryInfo>("--dummy_dlls", "指定 DummyDll 路径。").LegalFilePathsOnly();
            AllowDuplicates = new Option<bool>("--allow_duplicates", "同名资源导出为 \"name (n)\" 而不是跳过（亦即配置中的 allowDuplicates）。");
            Overwrite = new Option<bool>("--overwrite", "覆盖此前导出留下的同名文件而不是跳过这些资源。本次运行内的资源互相不覆盖。");
            DropAlpha = new Option<bool>("--drop_alpha", "写出无 alpha 通道的纹理图，全部像素不透明。适用于 alpha 只是着色器遮罩而非透明的纹理：图像将显示其下存储的颜色，如同 Jpeg。");
            RawResourceData = new Option<bool>("--raw_resource_data", "配合 --export_type Raw，把 Texture2D/AudioClip/VideoClip 存在 .resS/.resource 中的数据随 .dat 一并写出为 name.resS 或 name.resource。");
            RawByteArray = new Option<bool>("--raw_byte_array", "配合 --export_type Raw，当 MonoBehaviour 首字段是 byte 数组时随 .dat 写出为 name.bytes。无 typetree 的文件不声明该字段类型：按名称后四字节作为数组长度。");
            NoAlphaMask = new Option<bool>("--no_alpha_mask", "导出不带 alpha 贴图的精灵。Unity 把 alpha 存在第二张贴图里（ETC1 分离 alpha）的精灵默认会从那里取 alpha；其余精灵不受影响。");
            KeepSpriteSize = new Option<bool>("--keep_sprite_size", "按精灵自身 rect 尺寸导出，把 Unity 打包图集时裁掉的透明边补回来，而不是只导出裁剪部分。");
            UnpackNormalMaps = new Option<bool>("--unpack_normal_maps", "把 Unity 压缩存储的法线贴图（DXT5nm 或 BC5，仅 x/y）导出为普通法线图：x 在红、y 在绿、z 由蓝重建、alpha 不透明。其他纹理不受影响。");
            Input = new Argument<FileInfo>("input_path", "输入文件/文件夹。").LegalFilePathsOnly();
            Output = new Argument<DirectoryInfo>("output_path", "输出文件夹。").LegalFilePathsOnly();

            Key = new Option<byte>("--key", result =>
            {
                return ParseKey(result.Tokens.Single().Value);
            }, false, "解密 MiHoYoBinData 的 XOR 密钥。");

            TypeFilter.AddValidator(FilterValidator);
            MaxExportTasks.AddValidator(result =>
            {
                if (result.GetValueOrDefault<int>() < 0)
                {
                    result.ErrorMessage = "--max_export_tasks: give 0 (one per CPU core) or a positive count.";
                }
            });
            Key.AddValidator(result =>
            {
                var value = result.Tokens.Single().Value;
                try
                {
                    ParseKey(value);
                }
                catch (Exception e)
                {
                    result.ErrorMessage = "无效的字节值。\n" + e.Message;
                }
            });

            GameName.FromAmong(GameManager.GetGameNames());

            LoggerFlags.SetDefaultValue(new LoggerEvent[] { LoggerEvent.Debug, LoggerEvent.Info, LoggerEvent.Warning, LoggerEvent.Error });
            GroupAssetsType.SetDefaultValue(AssetGroupOption.ByType);
            AssetExportType.SetDefaultValue(ExportType.Convert);
            ImageFormat.SetDefaultValue(AssetStudio.ImageFormat.Png);
            FileNameFormat.SetDefaultValue(AssetStudio.FileNameFormat.Name);
            MaxExportTasks.SetDefaultValue(0);
            MapOp.SetDefaultValue(MapOpType.None);
            MapType.SetDefaultValue(ExportListType.XML);
            KeyIndex.SetDefaultValue(0);
        }

        public byte ParseKey(string value)
        {
            if (value.StartsWith("0x"))
            {
                value = value[2..];
                return Convert.ToByte(value, 0x10);
            }
            else
            {
                return byte.Parse(value);
            }
        }

        public Options Bind(BindingContext bindingContext) => GetBoundValue(bindingContext);

        // "Warning,Error", "Warning|Error" and "Warning Error" all give Warning and Error. An unknown name is a parse
        // error: before, "Warning|Error" failed to parse, printed the help and still exited 0, so nothing was exported.
        public static LoggerEvent[] ParseLoggerFlags(ArgumentResult result)
        {
            var flags = new List<LoggerEvent>();
            foreach (var token in result.Tokens)
            {
                foreach (var name in token.Value.Split(new[] { ',', '|' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (!Enum.TryParse<LoggerEvent>(name, true, out var flag) || !Enum.IsDefined(flag) || int.TryParse(name, out _))
                    {
                        result.ErrorMessage = $"Unknown log event \"{name}\" in --logger_flags. Use {string.Join(", ", Enum.GetNames<LoggerEvent>())}.";
                        return Array.Empty<LoggerEvent>();
                    }
                    flags.Add(flag);
                }
            }
            return flags.ToArray();
        }

        // Each value is a file of regexes (one per line) when such a file exists, and a regex otherwise. Every value
        // given is used: before, a second value threw, and a file path with a backslash was rejected as a bad regex.
        public static Regex[] ParseRegexFilters(ArgumentResult result)
        {
            var optionName = (result.Parent as OptionResult)?.Option.Name ?? "filter";
            var items = new List<Regex>();
            foreach (var token in result.Tokens)
            {
                var value = token.Value;
                if (File.Exists(value))
                {
                    var lineNumber = 0;
                    foreach (var line in File.ReadLines(value))
                    {
                        lineNumber++;
                        if (string.IsNullOrWhiteSpace(line))
                        {
                            continue;
                        }
                        if (!TryCreateRegex(line, out var regex, out var error))
                        {
                            result.ErrorMessage = $"--{optionName}: line {lineNumber} of \"{value}\" is not a valid regex: {error}";
                            return Array.Empty<Regex>();
                        }
                        items.Add(regex);
                    }
                }
                else if (string.IsNullOrWhiteSpace(value))
                {
                    result.ErrorMessage = $"--{optionName}: empty value.";
                    return Array.Empty<Regex>();
                }
                else if (TryCreateRegex(value, out var regex, out var error))
                {
                    items.Add(regex);
                }
                else
                {
                    result.ErrorMessage = $"--{optionName}: \"{value}\" is neither a file nor a valid regex: {error}";
                    return Array.Empty<Regex>();
                }
            }
            return items.ToArray();
        }

        // Each value is a PathID, or several joined with ',', or a file with one PathID per line when such a file
        // exists. PathIDs are often negative: "--path_ids -123" works, as does "--path_ids=-123,456".
        public static long[] ParsePathIDs(ArgumentResult result)
        {
            var ids = new List<long>();
            foreach (var token in result.Tokens)
            {
                var value = token.Value;
                if (File.Exists(value))
                {
                    var lineNumber = 0;
                    foreach (var line in File.ReadLines(value))
                    {
                        lineNumber++;
                        if (string.IsNullOrWhiteSpace(line))
                        {
                            continue;
                        }
                        if (!TryParsePathID(line, out var id))
                        {
                            result.ErrorMessage = $"--path_ids: line {lineNumber} of \"{value}\" is not a PathID: \"{line.Trim()}\"";
                            return Array.Empty<long>();
                        }
                        ids.Add(id);
                    }
                    continue;
                }
                foreach (var item in value.Split(','))
                {
                    if (!TryParsePathID(item, out var id))
                    {
                        result.ErrorMessage = $"--path_ids: \"{value}\" is neither a file nor PathIDs joined with ','.";
                        return Array.Empty<long>();
                    }
                    ids.Add(id);
                }
            }
            return ids.ToArray();
        }

        private static bool TryParsePathID(string text, out long id)
        {
            return long.TryParse(text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out id);
        }

        private static bool TryCreateRegex(string pattern, out Regex regex, out string error)
        {
            try
            {
                regex = new Regex(pattern, RegexOptions.IgnoreCase);
                error = null;
                return true;
            }
            catch (ArgumentException e)
            {
                regex = null;
                error = e.Message;
                return false;
            }
        }

        public void FilterValidator(OptionResult result)
        {
            var values = result.Tokens.Select(x => x.Value).ToArray();
            foreach (var val in values)
            {
                if (string.IsNullOrWhiteSpace(val))
                {
                    result.ErrorMessage = "空字符串。";
                    return;
                }

                try
                {
                    Regex.Match("", val, RegexOptions.IgnoreCase);
                }
                catch (ArgumentException e)
                {
                result.ErrorMessage = "无效的正则表达式。\n" + e.Message;
                    return;
                }
            }
        }

        protected override Options GetBoundValue(BindingContext bindingContext) =>
        new()
        {
            Silent = bindingContext.ParseResult.GetValueForOption(Silent),
            LoggerFlags = bindingContext.ParseResult.GetValueForOption(LoggerFlags),
            TypeFilter = bindingContext.ParseResult.GetValueForOption(TypeFilter),
            NameFilter = bindingContext.ParseResult.GetValueForOption(NameFilter),
            ContainerFilter = bindingContext.ParseResult.GetValueForOption(ContainerFilter),
            ExcludeNameFilter = bindingContext.ParseResult.GetValueForOption(ExcludeNameFilter),
            ExcludeContainerFilter = bindingContext.ParseResult.GetValueForOption(ExcludeContainerFilter),
            PathIDFilter = bindingContext.ParseResult.GetValueForOption(PathIDFilter),
            GameName = bindingContext.ParseResult.GetValueForOption(GameName),
            KeyIndex = bindingContext.ParseResult.GetValueForOption(KeyIndex),
            MapOp = bindingContext.ParseResult.GetValueForOption(MapOp),
            MapType = bindingContext.ParseResult.GetValueForOption(MapType),
            MapName = bindingContext.ParseResult.GetValueForOption(MapName),
            UnityVersion = bindingContext.ParseResult.GetValueForOption(UnityVersion),
            GroupAssetsType = bindingContext.ParseResult.GetValueForOption(GroupAssetsType),
            StripPrefix = bindingContext.ParseResult.GetValueForOption(StripPrefix),
            AssetExportType = bindingContext.ParseResult.GetValueForOption(AssetExportType),
            ImageFormat = bindingContext.ParseResult.GetValueForOption(ImageFormat),
            FileNameFormat = bindingContext.ParseResult.GetValueForOption(FileNameFormat),
            Key = bindingContext.ParseResult.GetValueForOption(Key),
            AIFile = bindingContext.ParseResult.GetValueForOption(AIFile),
            DummyDllFolder = bindingContext.ParseResult.GetValueForOption(DummyDllFolder),
            AllowDuplicates = bindingContext.ParseResult.GetValueForOption(AllowDuplicates),
            Overwrite = bindingContext.ParseResult.GetValueForOption(Overwrite),
            DropAlpha = bindingContext.ParseResult.GetValueForOption(DropAlpha),
            RawResourceData = bindingContext.ParseResult.GetValueForOption(RawResourceData),
            RawByteArray = bindingContext.ParseResult.GetValueForOption(RawByteArray),
            NoAlphaMask = bindingContext.ParseResult.GetValueForOption(NoAlphaMask),
            KeepSpriteSize = bindingContext.ParseResult.GetValueForOption(KeepSpriteSize),
            UnpackNormalMaps = bindingContext.ParseResult.GetValueForOption(UnpackNormalMaps),
            MaxExportTasks = bindingContext.ParseResult.GetValueForOption(MaxExportTasks),
            Extract = bindingContext.ParseResult.GetValueForOption(Extract),
            Input = bindingContext.ParseResult.GetValueForArgument(Input),
            Output = bindingContext.ParseResult.GetValueForArgument(Output)
        };
    }
}
