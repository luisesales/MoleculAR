using TMPro;
using UnityEngine;

// Put on any GameObject with a TMP_Text (or TMP_InputField) and set the key from the language JSON.
// The text is applied when the object is first enabled and again only if the language changes,
// so texts that a script changes at runtime (e.g. tooltips) are not overwritten when re-enabled.
[DisallowMultipleComponent]
public class LocalizedText : MonoBehaviour
{
    [SerializeField] private string key;

    private string appliedLanguage;

    public string Key
    {
        get => key;
        set
        {
            key = value;
            Refresh();
        }
    }

    private void OnEnable()
    {
        Localization.LanguageChanged += Refresh;
        if (appliedLanguage != Localization.CurrentLanguage || !Localization.IsInitialized)
            Refresh();
    }

    private void OnDisable()
    {
        Localization.LanguageChanged -= Refresh;
    }

    public void Refresh()
    {
        if (string.IsNullOrEmpty(key)) return;

        string value = Localization.Get(key);
        appliedLanguage = Localization.CurrentLanguage;

        // Input fields keep their own text; setting it on the inner TMP_Text would be overwritten.
        if (TryGetComponent(out TMP_InputField input))
        {
            input.SetTextWithoutNotify(value);
            return;
        }
        if (TryGetComponent(out TMP_Text text))
            text.text = value;
    }
}
