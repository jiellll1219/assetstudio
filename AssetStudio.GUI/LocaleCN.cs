using System.Collections.Generic;
using System.Windows.Forms;

namespace AssetStudio.GUI
{
    public static class LocaleCN
    {
        public static string T(string text) => _dict.TryGetValue(text, out var cn) ? cn : text;

        private static readonly Dictionary<string, string> _dict = new()
        {
            // Menu bar
            ["File"] = "文件",
            ["Load file"] = "加载文件",
            ["Load folder"] = "加载文件夹",
            ["Extract file"] = "解包文件",
            ["Extract folder"] = "解包文件夹",
            ["Reset"] = "重置",
            ["Abort"] = "中止",
            ["Options"] = "选项",
            ["Display all assets"] = "显示所有资源",
            ["Enable preview"] = "启用预览",
            ["Enable model preview"] = "启用模型预览",
            ["Filter models only"] = "仅筛选模型",
            ["Display asset information"] = "显示资源信息",
            ["Enable resolve dependencies"] = "启用依赖解析",
            ["Allow duplicates"] = "允许重名",
            ["Skip container recovery"] = "跳过容器恢复",
            ["Specify Unity version"] = "指定 Unity 版本",
            ["Specify UnityCN Key"] = "指定 UnityCN 密钥",
            ["Specify Game"] = "指定游戏",
            ["Specify AI version"] = "指定 AI 版本",
            ["None"] = "无",
            ["Export options"] = "导出选项",
            ["Model"] = "模型",
            ["Export all objects (split)"] = "导出全部对象（分离）",
            ["Export selected objects (split)"] = "导出选中对象（分离）",
            ["Export selected objects (split) + selected AnimationClips"] = "导出选中对象（分离）+ 选中动画",
            ["Export selected objects (merge)"] = "导出选中对象（合并）",
            ["Export selected objects (merge) + selected AnimationClips"] = "导出选中对象（合并）+ 选中动画",
            ["Export selected nodes (split)"] = "导出选中节点（分离）",
            ["Export selected nodes (split) + selected AnimationClips"] = "导出选中节点（分离）+ 选中动画",
            ["Export"] = "导出",
            ["All assets"] = "全部资源",
            ["Selected assets"] = "选中资源",
            ["Filtered assets"] = "已筛选资源",
            ["Animator + selected AnimationClips"] = "动画器 + 选中动画",
            ["Raw"] = "原始",
            ["Dump"] = "转储",
            ["JSON"] = "JSON",
            ["Asset list to XML"] = "资源列表转XML",
            ["Scene hierarchy"] = "场景层级",
            ["Filter Type"] = "筛选类型",
            ["All"] = "全部",
            ["Debug"] = "调试",
            ["Show error message"] = "显示错误信息",
            ["Export class structures"] = "导出类结构",
            ["Enable Console"] = "启用控制台",
            ["Clear Console"] = "清空控制台",
            ["Enable file logging"] = "启用文件日志",
            ["Logged events"] = "日志事件",
            ["Misc."] = "杂项",
            ["Build Map"] = "构建映射",
            ["Build Both"] = "构建全部",
            ["Clear Map"] = "清除映射",
            ["Build AssetMap"] = "构建资源映射",
            ["AssetMap Type"] = "资源映射类型",
            ["Load AI"] = "加载 AI",
            ["Load CABMap"] = "加载 CABMap",
            ["Asset Browser"] = "资源浏览器",

            // Tab pages
            ["Scene Hierarchy"] = "场景层级",
            ["Asset List"] = "资源列表",
            ["Asset Classes"] = "资源类",
            ["Preview"] = "预览",

            // Column headers
            ["Name"] = "名称",
            ["Container"] = "容器",
            ["Type"] = "类型",
            ["PathID"] = "路径ID",
            ["Size"] = "大小",
            ["ID"] = "ID",

            // Context menu
            ["Copy text"] = "复制文本",
            ["Export selected assets"] = "导出选中资源",
            ["Export Animator + selected AnimationClips"] = "导出动画器 + 选中动画",
            ["Go to scene hierarchy"] = "转到场景层级",
            ["Show original file"] = "显示原始文件",

            // Status bar
            ["Ready"] = "就绪",

            // Search placeholder
            ["Search (with Ctrl to check result, with Shift for all, alt for parent nodes)"] = "搜索（Ctrl 查看结果，Shift 全部，Alt 父节点）",
            ["Search"] = "搜索",

            // Placeholder
            ["Source"] = "源文件",
            ["Enter name of Map here"] = "在此输入映射名称",
            ["Enter name of AssetMap here"] = "在此输入资源映射名称",

            // Tooltip
            ["Check this option will display all types assets. Not extractable assets can export the RAW file."] = "勾选后将显示所有类型资源。不可提取的资源可导出原始文件。",
            ["Toggle the loading and preview of readable assets, such as images, sounds, text, etc.\r\nDisable preview if you have performance or compatibility issues."] = "切换可读资源（如图片、声音、文本等）的加载和预览。\r\n如果遇到性能或兼容性问题，请禁用预览。",
            ["Toggle the overlay that shows information about each asset, eg. image size, format, audio bitrate, etc."] = "切换显示每个资源信息的叠加层，例如图像尺寸、格式、音频比特率等。",
            ["Toggle the behaviour of loading assets.\r\nDisable to load file(s) without its dependencies."] = "切换加载资源的行为。\r\n禁用以加载文件时不包含其依赖项。",
            ["Toggle the behaviour of exporting assets.\r\nEnable to allow assets with duplicate names to be exported."] = "切换导出资源的行为。\r\n启用后允许导出具有重复名称的资源。",
            ["Skips the container recovery step.\nImproves loading when dealing with a large number of files."] = "跳过容器恢复步骤。\n处理大量文件时可提高加载速度。",

            // Audio player
            ["Audio Engine supplied by FMOD by Firelight Technologies."] = "音频引擎由 Firelight Technologies 的 FMOD 提供。",
            ["0:00.0 / 0:00.0"] = "0:00.0 / 0:00.0",
            ["Stopped"] = "已停止",
            ["Loop"] = "循环",
            ["Stop"] = "停止",
            ["Pause"] = "暂停",
            ["Play"] = "播放",
            ["Resume"] = "继续",
            ["Playing"] = "播放中",
            ["Paused"] = "已暂停",
            ["Paused "] = "已暂停 ",

            // Export options form
            ["OK"] = "确定",
            ["Cancel"] = "取消",
            ["Remove"] = "移除",
            ["Add"] = "添加",
            ["Texture mapping options:"] = "纹理映射选项：",
            ["UV mapping options:"] = "UV 映射选项：",
            ["Selected unity type can:"] = "选中的 Unity 类型可：",
            ["Parse"] = "解析",
            ["Minimal AssetMap"] = "最小化资源映射",
            ["Group exported assets by"] = "资源分组方式",
            ["Open folder after export"] = "导出后打开文件夹",
            ["Restore TextAsset extension name"] = "还原 TextAsset 扩展名",
            ["Encrypted MiHoYoBinData\r\n"] = "加密 MiHoYoBinData\r\n",
            ["Convert AudioClip to WAV(PCM)"] = "转换 AudioClip 为 WAV(PCM)",
            ["Convert Texture2D"] = "转换 Texture2D",
            ["Collect animations"] = "收集动画",
            ["Fbx"] = "FBX",
            ["Export materials"] = "导出材质",
            ["Export blendshape"] = "导出混合形状",
            ["Export animations"] = "导出动画",
            ["ScaleFactor"] = "缩放系数",
            ["FBXFormat"] = "FBX 格式",
            ["FBXVersion"] = "FBX 版本",
            ["BoneSize"] = "骨骼大小",
            ["Export skins"] = "导出蒙皮",
            ["FilterPrecision"] = "滤镜精度",
            ["All nodes cast to bone"] = "所有节点转为骨骼",
            ["Export all nodes"] = "导出所有节点",
            ["EulerFilter"] = "欧拉滤镜",

            // ExportOptions.cs tooltips
            ["Type options status:"] = "类型选项状态：",
            ["UVs options status:"] = "UV 选项状态：",
            ["Texture options status:"] = "纹理选项状态：",
            ["Value"] = "值",
            ["Key in Hex"] = "十六进制密钥",

            // Asset Browser
            ["Load AssetMap"] = "加载资源映射",
            ["Clear"] = "清除",
            ["Load Selected"] = "加载选中",
            ["Export Selected"] = "导出选中",

            // Unity version dialog
            ["Unity Version Required"] = "需要 Unity 版本",
            ["Example: 2020.3.48f1 or 6000.0.58f2"] = "示例：2020.3.48f1 或 6000.0.58f2",
            ["Select Assembly Folder"] = "选择程序集文件夹",
            ["Select Game Folder"] = "选择游戏文件夹",
            ["Select Output Folder"] = "选择输出文件夹",

            // Messages
            ["Warning"] = "警告",
            ["Finished"] = "已完成",
            ["Error in export"] = "导出出错",
            ["No Object selected for export."] = "未选中要导出的对象。",
            ["Empty node selected for export."] = "选中的节点为空。",
            ["Nothing exported."] = "无任何导出。",
            ["No Objects available for export"] = "没有可导出的对象",
            ["No Object selected for export."] = "未选中要导出的对象。",
            ["No exportable assets loaded"] = "未加载可导出的资源",
            ["Only supported export."] = "仅支持导出。",
            ["Can be exported/previewed as JSON if data is a valid JSON (check XOR)."] = "如果数据是有效的 JSON（检查 XOR），可作为 JSON 导出/预览。",
            ["Unsupported image for preview"] = "不支持的图像格式，无法预览",
            ["Unsupported font for preview. Try to export."] = "不支持的字体格式，无法预览，请尝试导出。",
            ["Mesh can't be previewed."] = "无法预览网格。",
            ["Unable to preview this mesh"] = "无法预览此网格",
            ["Unable to preview this model"] = "无法预览此模型",
            ["Unsupported sprite for preview."] = "不支持的精灵格式，无法预览。",
            ["Shader is too large to parse"] = "着色器过大，无法解析",
            ["Serialized Shader can't be read"] = "无法读取序列化着色器",
            ["Legacy animation is not supported"] = "不支持旧版动画",
            ["No root nodes found selected."] = "未找到选中的根节点。",
            ["Invalid Regex.\n"] = "无效的正则表达式。\n",

            // Status messages
            ["Decompressing "] = "正在解压 ",
            [" ..."] = " ...",
            ["Building asset list..."] = "正在构建资源列表...",
            ["Building tree structure..."] = "正在构建树结构...",
            ["Updating Containers..."] = "正在更新容器...",
            ["Updated !!"] = "已更新 !!",
            ["Cleared !!"] = "已清除 !!",
            ["Scanning for files..."] = "正在扫描文件...",
            ["Loading..."] = "正在加载...",
            ["Loading "] = "正在加载 ",
            ["Read assets..."] = "正在读取资源...",
            ["Process Assets..."] = "正在处理资源...",
            ["Resolving Dependencies..."] = "正在解析依赖...",
            ["Building CABMap..."] = "正在构建 CABMap...",
            ["Building AssetMap..."] = "正在构建资源映射...",
            ["Downloading..."] = "正在下载...",

            // Logger messages translated
            ["Building asset list has been cancelled !!"] = "构建资源列表已取消 !!",
            ["Processing asset namnes has been cancelled !!"] = "处理资源名称已取消 !!",
            ["Processing containers been cancelled !!"] = "处理容器已取消 !!",
            ["Processing subitems been cancelled !!"] = "处理子项已取消 !!",
            ["Building tree structure been cancelled !!"] = "构建树结构已取消 !!",
            ["Reading assets has been cancelled !!"] = "读取资源已取消 !!",
            ["Processing assets has been cancelled !!"] = "处理资源已取消 !!",
            ["Building CABMap has been cancelled !!"] = "构建 CABMap 已取消 !!",
            ["Building AssetMap has been cancelled !!"] = "构建资源映射已取消 !!",
            ["Processing class structure been cancelled !!"] = "处理类结构已取消 !!",
            ["Loading files has been aborted !!"] = "加载文件已中止 !!",
            ["Skip container is enabled, aborting..."] = "已启用跳过容器，正在中止...",
            ["Aborting...."] = "正在中止...",
            ["Scene Hierarchy dumped sucessfully !!"] = "场景层级已成功转储 !!",
            ["AssetMap build successfully !!"] = "资源映射构建成功 !!",
            ["AssetMap was not loaded"] = "资源映射未加载",
            ["AssetIndex was not loaded"] = "资源索引未加载",
            ["Loaded !!"] = "已加载 !!",
            ["CABMap is not build, skip resolving dependencies..."] = "CABMap 未构建，跳过依赖解析...",
            ["Invalid Key !!"] = "无效的密钥 !!",
            ["Could not load AI versions !!"] = "无法加载 AI 版本 !!",
            ["Could not load AI !!"] = "无法加载 AI !!",
            ["log file is already in use, disabling..."] = "日志文件已被占用，正在禁用...",
            ["Unable to detect Unity version for:\n"] = "无法检测 Unity 版本：\n",
            ["\n\nPlease enter the Unity version:"] = "\n\n请输入 Unity 版本：",
            ["Map name is empty, please enter any name in ComboBox above"] = "映射名称为空，请在上方下拉框中输入名称",
            ["Map already exist, Do you want to override it ?"] = "映射已存在，是否覆盖？",
            ["Map will be deleted, this can't be undone, continue ?"] = "此映射将被删除且无法撤销，是否继续？",
            ["Name has invalid characters !!"] = "名称包含无效字符 !!",
            ["no productName"] = "无产品名",
            ["Invalid Game !!"] = "无效的游戏 !!",
            ["Invalid key index !!"] = "无效的密钥索引 !!",
            ["Invalid byte value.\n"] = "无效的字节值。\n",
            ["Empty string."] = "空字符串。",
            ["is not a valid path."] = "不是有效路径。",
            ["All types|*.*"] = "所有类型|*.*",
            ["MessagePack AssetMap File|*.map"] = "MessagePack 资源映射文件|*.map",
            ["Asset Index JSON File|*.json"] = "资源索引 JSON 文件|*.json",
            ["CABMap File|*.bin"] = "CABMap 文件|*.bin",
            ["Unable to find file "] = "无法找到文件 ",
            [", skipping..."] = "，正在跳过...",
            ["Invalid regex "] = "无效的正则表达式 ",

            // Audio format names
            ["Acc"] = "ACC",
            ["AIFF"] = "AIFF",
            ["Impulse tracker"] = "Impulse Tracker",
            ["Protracker / Fasttracker MOD"] = "Protracker / Fasttracker MOD",
            ["MP2/MP3 MPEG"] = "MP2/MP3 MPEG",
            ["Ogg vorbis"] = "Ogg Vorbis",
            ["ScreamTracker 3"] = "ScreamTracker 3",
            ["Microsoft WAV"] = "Microsoft WAV",
            ["FastTracker 2 XM"] = "FastTracker 2 XM",
            ["Xbox360 XMA"] = "Xbox360 XMA",
            ["PlayStation Portable ADPCM"] = "PlayStation Portable ADPCM",
            ["iPhone"] = "iPhone",
            ["Unknown"] = "未知",

            // Compression format names
            ["PCM"] = "PCM",
            ["Vorbis"] = "Vorbis",
            ["ADPCM"] = "ADPCM",
            ["MP3"] = "MP3",
            ["PSVita ADPCM"] = "PSVita ADPCM",
            ["AAC"] = "AAC",
            ["Nintendo 3DS/Wii DSP"] = "Nintendo 3DS/Wii DSP",
            ["PSVita ATRAC9"] = "PSVita ATRAC9",

            // Width/Height etc (info overlay)
            ["Width: "] = "宽度：",
            ["\nHeight: "] = "\n高度：",
            ["\nFormat: "] = "\n格式：",
            ["\nFilter Mode: Point "] = "\n过滤模式：点采样 ",
            [": Bilinear "] = "：双线性 ",
            [": Trilinear "] = "：三线性 ",
            ["\nAnisotropic level: "] = "\n各向异性级别：",
            ["\nMip map bias: "] = "\nMip 贴图偏移：",
            ["\nWrap mode: Repeat"] = "\n环绕模式：重复",
            [": Clamp"] = "：钳制",
            ["\nChannels: "] = "\n通道：",
            ["Compression format: "] = "压缩格式：",

            // Model preview
            ["Using OpenGL Version: "] = "使用 OpenGL 版本：",
            ["'Mouse Left'=Rotate | 'Mouse Right'=Move | 'Mouse Wheel'=Zoom \n"] = "'鼠标左键'=旋转 | '鼠标右键'=移动 | '鼠标滚轮'=缩放 \n",
            ["'Ctrl W'=Wireframe | 'Ctrl S'=Shade | 'Ctrl N'=ReNormal "] = "'Ctrl+W'=线框 | 'Ctrl+S'=着色 | 'Ctrl+N'=重新计算法线 ",
            ["'Ctrl'+'R'/'G'/'B'/'A' for Channel Toggle"] = "'Ctrl'+'R'/'G'/'B'/'A' 切换通道",

            // Progress/export status
            ["Finished extracting "] = "解包完成，共提取 ",
            [" files."] = " 个文件。",
            ["No Unity file can be loaded."] = "无法加载 Unity 文件。",
            ["Finished loading "] = "加载完成，共 ",
            [" files with "] = " 个文件，含 ",
            [" exportable assets"] = " 个可导出资源",
            [" and "] = "，其中 ",
            [" assets failed to read"] = " 个资源读取失败",
            ["Finished exporting class structures"] = "类结构导出完成",
            ["Finished exporting "] = "导出完成：",
            [" assets."] = " 个资源。",
            [" assets skipped (not extractable or files already exist)"] = " 个资源跳过（不可提取或文件已存在）",
            ["Finished exporting asset list with "] = "资源列表导出完成，共 ",
            [" items."] = " 项。",

            // FMOD errors
            ["FMOD error! "] = "FMOD 错误！",

            // Loading AI
            ["Loading AI v"] = "正在加载 AI v",
            ["Loading AI..."] = "正在加载 AI...",
            ["Target Game is "] = "目标游戏：",
            ["Target Game type is "] = "目标游戏类型：",

            ["Found "] = "找到 ",
            [" files"] = " 个文件",
            [" deleted successfully !!"] = " 已成功删除 !!",

            // Export types
            ["Exporting "] = "正在导出 ",
            ["Export "] = "导出 ",
            [" error\r\n"] = " 出错\r\n",

            // Misc
            ["Tga"] = "TGA",
            ["Jpeg"] = "JPEG",
            ["Png"] = "PNG",
            ["Bmp"] = "BMP",
            ["Binary"] = "二进制",
            ["Ascii"] = "ASCII",
            ["type name"] = "类型名",
            ["container path"] = "容器路径",
            ["source file name"] = "源文件名",
            ["do not group"] = "不分组",
            ["Error"] = "错误",

            // Additional translations for MainForm.cs
            ["Select the save folder"] = "选择保存文件夹",
            ["Preview "] = "预览 ",
            ["\nFilter Mode: Bilinear "] = "\n过滤模式：双线性 ",
            ["\nFilter Mode: Trilinear "] = "\n过滤模式：三线性 ",
            ["\nWrap mode: Clamp"] = "\n环绕模式：钳制",
            [" (cached)"] = "（已缓存）",
            ["You are using an old version of FMOD "] = "您使用的是旧版本的 FMOD ",
            [".  This program requires "] = "。此程序需要 ",
            ["Scene Hierarchy dump | *.json"] = "场景层级转储 | *.json",
            ["Fbx file (*.fbx)|*.fbx"] = "FBX 文件 (*.fbx)|*.fbx",
            ["Filter Mode:"] = "过滤模式：",
            [" Hz"] = " Hz",

            // Asset count status
            ["Selected: "] = "已选：",
            ["Filtered: "] = "已筛选：",
            ["Total: "] = "合计：",
        };

        public static void LocalizeForm(Control control)
        {
            var text = control.Text;
            if (!string.IsNullOrEmpty(text) && _dict.TryGetValue(text, out var cn))
            {
                control.Text = cn;
            }

            if (control is ToolStrip toolStrip)
            {
                foreach (ToolStripItem item in toolStrip.Items)
                {
                    LocalizeToolStripItem(item);
                }
            }
            else if (control is DataGridView dgv)
            {
                foreach (DataGridViewColumn col in dgv.Columns)
                {
                    if (!string.IsNullOrEmpty(col.HeaderText) && _dict.TryGetValue(col.HeaderText, out var cnH))
                        col.HeaderText = cnH;
                }
            }
            else if (control is TabControl tabControl)
            {
                foreach (TabPage page in tabControl.TabPages)
                {
                    if (!string.IsNullOrEmpty(page.Text) && _dict.TryGetValue(page.Text, out var cnT))
                        page.Text = cnT;
                    LocalizeChildren(page);
                }
                return; // Avoid double-processing TabPage children
            }
            else if (control is ComboBox comboBox)
            {
                for (int i = 0; i < comboBox.Items.Count; i++)
                {
                    var item = comboBox.Items[i]?.ToString();
                    if (!string.IsNullOrEmpty(item) && _dict.TryGetValue(item, out var cnI))
                        comboBox.Items[i] = cnI;
                }
            }

            LocalizeChildren(control);
        }

        private static void LocalizeChildren(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                LocalizeForm(child);
            }
        }

        private static void LocalizeToolStripItem(ToolStripItem item)
        {
            var text = item.Text;
            if (!string.IsNullOrEmpty(text) && _dict.TryGetValue(text, out var cn))
            {
                item.Text = cn;
            }

            if (!string.IsNullOrEmpty(item.ToolTipText) && _dict.TryGetValue(item.ToolTipText, out var cnT))
            {
                item.ToolTipText = cnT;
            }

            if (item is ToolStripMenuItem menuItem)
            {
                foreach (ToolStripItem subItem in menuItem.DropDownItems)
                {
                    LocalizeToolStripItem(subItem);
                }
            }
        }
    }
}
