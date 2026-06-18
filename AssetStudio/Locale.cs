using System.Collections.Generic;

namespace AssetStudio
{
    public static class Locale
    {
        public static string T(string text) => _dict.TryGetValue(text, out var cn) ? cn : text;

        private static readonly Dictionary<string, string> _dict = new()
        {
            // Status messages
            ["Scanning for files..."] = "正在扫描文件...",
            ["Updating Containers..."] = "正在更新容器...",
            ["Updated !!"] = "已更新 !!",
            ["Read assets..."] = "正在读取资源...",
            ["Reading assets has been cancelled !!"] = "读取资源已取消 !!",
            ["Process Assets..."] = "正在处理资源...",
            ["Processing assets has been cancelled !!"] = "处理资源已取消 !!",
            ["Resolving Dependencies..."] = "正在解析依赖...",
            ["Building CABMap..."] = "正在构建 CABMap...",
            ["Building AssetMap..."] = "正在构建资源映射...",
            ["Building Both..."] = "正在构建全部...",
            ["Downloading..."] = "正在下载...",
            ["Parsing...."] = "正在解析...",
            ["Loaded !!"] = "已加载 !!",
            ["Loading files has been aborted !!"] = "加载文件已中止 !!",
            ["Loading "] = "正在加载 ",
            ["Decompressing "] = "正在解压 ",
            [" ..."] = " ...",
            ["Exporting "] = "正在导出 ",
            ["Export "] = "导出 ",
            [" error\r\n"] = " 出错\r\n",
            ["Nothing exported."] = "无任何导出。",
            ["Finished exporting "] = "导出完成：",

            // Errors
            ["Unable to load object"] = "无法加载对象",
            ["The Unity version has been stripped, please set the version in the options"] = "Unity 版本已被剥离，请在选项中设置版本",
            ["Error While Reading AssetIndex"] = "读取资源索引时出错",
            ["AssetMap was not loaded"] = "资源映射未加载",
            ["AssetIndex was not loaded"] = "资源索引未加载",
            ["Invalid Key !!"] = "无效的密钥 !!",
            ["log file is already in use, disabling..."] = "日志文件已被占用，正在禁用...",

            // Warning/Info
            ["CABMap is not build, skip resolving dependencies..."] = "CABMap 未构建，跳过依赖解析...",
            ["Could not load AI versions !!"] = "无法加载 AI 版本 !!",
            ["Could not load AI !!"] = "无法加载 AI !!",

            // Game type mismatch
            ["Game type mismatch, Expected "] = "游戏类型不匹配，期望 ",
            [" but got "] = " 但得到 ",
            [" !!(Game type mismatch)"] = " !!",

            // Loading messages
            ["Error while reading assets file "] = "读取资源文件时出错：",
            ["Error while reading bundle file "] = "读取 Bundle 文件时出错：",
            ["Error while reading web file "] = "读取 Web 文件时出错：",
            ["Error while reading block file "] = "读取 Block 文件时出错：",
            ["Error while reading blk file "] = "读取 Blk 文件时出错：",
            ["Error while reading mhy file "] = "读取 Mhy 文件时出错：",
            ["Error while reading Blb file "] = "读取 Blb 文件时出错：",
            ["Error while reading zip file "] = "读取 Zip 文件时出错：",
            ["Error while reading zip split file "] = "读取 Zip 分包文件时出错：",
            ["Error while reading zip entry "] = "读取 Zip 条目时出错：",
            ["Loading Block "] = "正在加载 Block ",
            ["Skipping standalone version of "] = "跳过独立版本：",
            ["Skipping "] = "跳过 ",
            ["Replacing standalone version of "] = "替换独立版本：",

            // Version detection
            ["Using detected Unity version for "] = "使用检测到的 Unity 版本：",
            ["Using default Unity version for "] = "使用默认 Unity 版本：",
            ["Detected Unity version from bundle: "] = "从 Bundle 检测到 Unity 版本：",
            ["Detected Unity version from "] = "检测到 Unity 版本：",

            // UnityCN
            ["[UnityCN] No Key is selected !!"] = "[UnityCN] 未选择密钥 !!",
            ["[UnityCN] Invalid Index, check if list is not empty !!"] = "[UnityCN] 无效索引，请检查列表是否为空 !!",

            // Build messages
            ["CABMap build successfully !! "] = "CABMap 构建成功 !! ",
            [" collisions found"] = " 个冲突",
            ["Map build successfully !! "] = "映射构建成功 !! ",
            ["CABMap was not build, "] = "CABMap 未构建，",
            ["AssetMap was not build, "] = "资源映射未构建，",
            ["AssetMap build successfully !!"] = "资源映射构建成功 !!",
            ["Building CABMap has been cancelled !!"] = "构建 CABMap 已取消 !!",
            ["Building AssetMap has been cancelled !!"] = "构建资源映射已取消 !!",
            ["Loaded "] = "已加载 ",
            [" was not loaded, "] = " 未加载，",
            ["Finished buidling AssetMap with "] = "资源映射构建完成，共 ",
            ["Processed "] = "已处理 ",
            ["Removed "] = "已移除 ",
            [", no assets found"] = "，未找到资源",

            // AIVersionManager
            ["Timeout occured while trying to download "] = "下载超时：",
            ["Failed to download "] = "下载失败：",
            ["Failed to parse latest commit "] = "解析最新提交失败：",
        };
    }
}
