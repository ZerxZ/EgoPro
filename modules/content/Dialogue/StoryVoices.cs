using EgoPro.Domain;
using EraScript.Kojo;

namespace EgoPro.Content;

/// <summary>场景和配音键只能组成包内相对路径。宿主负责按 Source 定位剧本所属的包。</summary>
public static class StoryVoices
{
    public static string? Find(string scene, StoryVoice? voice, string locale, Func<string, bool> exists)
    {
        if (voice is null || !ContentIds.Valid(scene) || !ValidKey(voice.Key)) return null;
        return EraVoiceResolver.Resolve(voice.Key, locale, (language, key) =>
        {
            string folder = language.Length == 0 ? "" : language + "/";
            string path = $"audio/voices/{folder}{scene}/{key}.ogg";
            return exists(path) ? path : null;
        }, fallbackLocale: "zh");
    }

    private static bool ValidKey(string key) => key.Split('.').All(part => part.Length > 0 &&
        part.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-'));
}
