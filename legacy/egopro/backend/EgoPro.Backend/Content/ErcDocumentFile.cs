namespace EgoPro.Backend;

/// <summary>角色及地图编辑器共用的单文件原子写入，避免热重载读取到半份源码。</summary>
internal static class ErcDocumentFile
{
    internal static void Write(string file, string content)
    {
        string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, content);
            File.Move(temp, file, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
