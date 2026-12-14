namespace EgoPro.Domain;

/// <summary>可由界面翻译的操作错误。文件系统错误保留原始异常。</summary>
public sealed class CampaignException(string key) : Exception(key)
{
    public string Key { get; } = key;
}
