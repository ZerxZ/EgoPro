namespace EgoPro.Backend;

internal static class PlayerGuide
{
    internal static void Write(string directory, EgoProProjectManifest project, string executable, bool hasRuntime)
    {
        var launch = hasRuntime
            ? $"运行 {executable}.exe。启动器的授权文件位于 licenses/EgoPro/。"
            : "本包提供项目内容。使用已安装的 EgoPro 启动器打开本目录。";
        var text = $"""
            {project.Title}  v{project.Version}
            {project.Author}

            {launch}
            也可在启动器命令行使用 --project "项目目录"。
            {project.ModsDir}/ 存放独立 Mod，{project.SavesDir}/ 保存本项目进度。
            请仅挂载有权使用的本机卡库和素材。

            EgoPro 启动器
            {ProjectLicense.Notice}
            项目内容与各 Mod 的授权请查阅作者随附的说明。
            """;
        File.WriteAllText(Path.Combine(directory, "README_PLAYER.txt"), text);
    }
}
