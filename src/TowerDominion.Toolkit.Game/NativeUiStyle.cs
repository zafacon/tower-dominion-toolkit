using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TowerDominion.Toolkit.Game;

// Cache assets rather than scene-owned controls; retry missing assets independently.
internal static class NativeUiStyle
{
    internal static TMP_FontAsset? HeadingFont { get; private set; }
    internal static Sprite? ButtonSprite { get; private set; }
    internal static Sprite? CloseIcon { get; private set; }
    internal static Sprite? PanelSprite { get; private set; }
    internal static Image.Type ButtonType { get; private set; }
    internal static Image.Type PanelType { get; private set; }
    internal static float ButtonScale { get; private set; } = 1;
    internal static float PanelScale { get; private set; } = 1;
    internal static int Revision { get; private set; }
    private static float nextScan;
    internal static void Refresh()
    {
        if (Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + 2f;
        if (HeadingFont == null)
            foreach (var font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (font == null || font.name != "BebasNeue-Regular SDF") continue;
                HeadingFont = font; Revision++; break;
            }
        if (ButtonSprite != null && CloseIcon != null && PanelSprite != null) return;
        foreach (var image in Resources.FindObjectsOfTypeAll<Image>())
        {
            if (image == null || image.sprite == null) continue;
            if (PanelSprite == null && image.sprite.name == "border_32" && image.name == "Background")
            {
                PanelSprite = image.sprite; PanelType = image.type; PanelScale = image.pixelsPerUnitMultiplier; Revision++;
            }
            if (image.sprite.name != "button_8" || image.name != "Close" ||
                image.transform.parent?.name != "Header" || image.transform.parent?.parent?.name != "Panel") continue;
            if (ButtonSprite == null)
            {
                ButtonSprite = image.sprite; ButtonType = image.type; ButtonScale = image.pixelsPerUnitMultiplier; Revision++;
            }
            if (CloseIcon == null && image.transform.Find("Icon")?.GetComponent<Image>()?.sprite is { } icon && icon != null)
            { CloseIcon = icon; Revision++; }
        }
    }
    internal static void ApplyButton(Image image)
    {
        image.color = Color.white;
        if (ButtonSprite == null) return;
        image.sprite = ButtonSprite; image.type = ButtonType; image.pixelsPerUnitMultiplier = ButtonScale;
    }
    internal static void ApplyPanel(Image image)
    {
        if (PanelSprite == null) return;
        image.sprite = PanelSprite; image.type = PanelType; image.pixelsPerUnitMultiplier = PanelScale;
    }
    internal static void ApplyHeading(TextMeshProUGUI text)
    {
        if (HeadingFont != null) text.font = HeadingFont;
        text.fontStyle = FontStyles.Bold | FontStyles.Italic;
    }
}
