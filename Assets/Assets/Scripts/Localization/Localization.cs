using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// Entry point for every translated text in the app.
// Each language is a JSON file in Assets/Resources/Localization/<code>.json (e.g. pt-BR.json, en.json).
// Device in Brazilian Portuguese -> pt-BR. Any other language -> English.
// To add a language: create <code>.json with the same keys and update ResolveLanguage.
public static class Localization
{
    public const string Portuguese = "pt-BR";
    public const string English = "en";

    private const string ResourcesFolder = "Localization/";

    // Fired after the language changes, so LocalizedText components refresh themselves.
    public static event Action LanguageChanged;

    public static string CurrentLanguage { get; private set; }
    public static bool IsInitialized => currentTable != null;

    private static Dictionary<string, string> currentTable;
    private static Dictionary<string, string> fallbackTable;
    private static readonly HashSet<string> reportedMissingKeys = new HashSet<string>();

    // Placeholder values typed in the Model assets that also need translation.
    private static readonly Dictionary<string, string> modelPlaceholderKeys = new Dictionary<string, string>
    {
        { "Não Inserido", "model.placeholder.notInserted" },
        { "Não Inserida", "model.placeholder.notInserted" },
        { "Não Contada", "model.placeholder.notCounted" },
        { "Nenhuma", "model.placeholder.none" },
    };

    [Serializable]
    private class LanguageFile
    {
        public string language;
        public Entry[] entries;
    }

    [Serializable]
    private class Entry
    {
        public string key;
        public string value;
    }

    // Called by GameController.Awake. Also runs automatically on the first Get,
    // so texts that load before the GameController are translated too.
    public static void Initialize(string forcedLanguage = null)
    {
        string language = string.IsNullOrEmpty(forcedLanguage) ? DetectDeviceLanguage() : forcedLanguage;
        if (IsInitialized && language == CurrentLanguage) return;
        SetLanguage(language);
    }

    public static void SetLanguage(string language)
    {
        Dictionary<string, string> table = LoadTable(language);
        if (table == null && language != English)
        {
            Debug.LogWarning($"[Localization] Language '{language}' not found, using '{English}'.");
            language = English;
            table = LoadTable(English);
        }

        CurrentLanguage = language;
        currentTable = table ?? new Dictionary<string, string>();
        fallbackTable = language == English ? null : LoadTable(English);
        reportedMissingKeys.Clear();
        Debug.Log($"[Localization] Language: {CurrentLanguage}");
        LanguageChanged?.Invoke();
    }

    public static string Get(string key)
    {
        EnsureInitialized();
        if (string.IsNullOrEmpty(key)) return string.Empty;
        if (currentTable.TryGetValue(key, out string value)) return value;
        if (fallbackTable != null && fallbackTable.TryGetValue(key, out value)) return value;

        if (reportedMissingKeys.Add(key))
            Debug.LogWarning($"[Localization] Missing key '{key}' in '{CurrentLanguage}'.");
        return key;
    }

    // Only looks at the current language (no fallback), for optional texts.
    public static bool TryGet(string key, out string value)
    {
        EnsureInitialized();
        return currentTable.TryGetValue(key, out value);
    }

    // Text coming from a Model asset (typed in Portuguese). Optional per-model translation in the JSON:
    // "model.<asset file name>.<field>" (e.g. model.TripsinaPrimaria.applications).
    // Without it, known placeholders ("Não Inserido"...) are translated and the rest stays as typed.
    public static string ModelText(Model model, string field, string value)
    {
        if (model != null && TryGet($"model.{((UnityEngine.Object)model).name}.{field}", out string translated))
            return translated;
        if (CurrentLanguage == Portuguese)
            return value;
        if (value != null && modelPlaceholderKeys.TryGetValue(value.Trim(), out string placeholderKey))
            return Get(placeholderKey);
        return value;
    }

    public static string DetectDeviceLanguage()
    {
        return ResolveLanguage(GetDeviceLocaleTag());
    }

    // "pt-BR", "pt_BR", "pt-Latn-BR" -> pt-BR. Portuguese without a country is treated as pt-BR.
    // Everything else (including pt-PT) -> English.
    public static string ResolveLanguage(string localeTag)
    {
        if (string.IsNullOrEmpty(localeTag)) return English;

        string[] parts = localeTag.Replace('_', '-').ToLowerInvariant().Split('-');
        if (parts[0] != "pt") return English;
        if (parts.Length == 1) return Portuguese;

        for (int i = 1; i < parts.Length; i++)
            if (parts[i] == "br") return Portuguese;
        return English;
    }

    private static string GetDeviceLocaleTag()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        // CultureInfo is not reliable on Android; ask the system locale directly.
        try
        {
            using (var localeClass = new AndroidJavaClass("java.util.Locale"))
            using (var locale = localeClass.CallStatic<AndroidJavaObject>("getDefault"))
            {
                return locale.Call<string>("toLanguageTag");
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Localization] Could not read Android locale: {e.Message}");
        }
#endif
        try
        {
            string culture = CultureInfo.CurrentUICulture.Name;
            if (!string.IsNullOrEmpty(culture)) return culture;
        }
        catch (Exception) { }

        return Application.systemLanguage == SystemLanguage.Portuguese ? "pt" : "en";
    }

    private static void EnsureInitialized()
    {
        if (!IsInitialized) Initialize();
    }

    private static Dictionary<string, string> LoadTable(string language)
    {
        TextAsset file = Resources.Load<TextAsset>(ResourcesFolder + language);
        if (file == null) return null;

        LanguageFile data;
        try
        {
            data = JsonUtility.FromJson<LanguageFile>(file.text);
        }
        catch (Exception e)
        {
            Debug.LogError($"[Localization] Invalid JSON in {language}.json: {e.Message}");
            return null;
        }

        var table = new Dictionary<string, string>();
        if (data?.entries == null) return table;
        foreach (Entry entry in data.entries)
        {
            if (string.IsNullOrEmpty(entry.key)) continue;
            if (table.ContainsKey(entry.key))
                Debug.LogWarning($"[Localization] Duplicate key '{entry.key}' in {language}.json.");
            table[entry.key] = entry.value ?? string.Empty;
        }
        return table;
    }
}
