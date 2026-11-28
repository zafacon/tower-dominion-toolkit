using Il2CppNvizzio.Game.UI.Views;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using TowerDominion.Toolkit.Modules;

namespace TowerDominion.Toolkit.Game;

// Read-only scene-owned controls; no native gameplay callbacks.
internal sealed class RunProfilePanel
{
    private RectTransform? root, panel, content;
    private TextMeshProUGUI? title, profileLabel;
    private Image? profileFace, panelFace;
    private int styleRevision = -1;
    private readonly List<TextMeshProUGUI> flatLabels = new();
    private readonly List<(Image Face, TextMeshProUGUI Label)> tabs = new();
    private readonly List<GameObject> rows = new();
    private static readonly Color Muted = new(.68f, .68f, .68f, 1);
    private static readonly Color Accent = new(.80f, .87f, .73f, 1);
    private ScrollRect? scroll;
    private Scrollbar? scrollbar;
    private bool resetScroll = true;
    private RunProfile? displayed;
    private int section, count = -1;
    private bool open;
    private RectTransform? attachedAnchor;
    private bool resultAnchor;
    private bool? lastResultVisibility;
    private float next;
    private static RectTransform? wheelPanel;
    private static readonly string[] Tabs = { "OVERVIEW", "MODIFIERS", "HISTORY" };

    internal static bool CapturesWheel()
    {
        if (wheelPanel == null || !wheelPanel.gameObject.activeInHierarchy) return false;
        var canvas = wheelPanel.GetComponentInParent<Canvas>();
        return RectTransformUtility.RectangleContainsScreenPoint(wheelPanel, Input.mousePosition,
            canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null);
    }

    private void Detach()
    {
        if (root != null)
        {
            root.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(root.gameObject);
        }
        root = null; panel = null; content = null; title = null; tabs.Clear(); rows.Clear();
        scroll = null; scrollbar = null; resetScroll = true;
        profileFace = null; panelFace = null; profileLabel = null; flatLabels.Clear(); styleRevision = -1;
        wheelPanel = null; displayed = null; open = false; count = -1;
        attachedAnchor = null; resultAnchor = false; lastResultVisibility = null;
    }

    internal void Update(bool consoleOpen)
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + .25f;
        try
        {
            ChainOfCommandModalVisibility.SampleViews();
            var profile = RunProfileTracker.Current;
            bool runActive = ToolkitMod.SavedChallenges?.RunActive == true && !ChallengeHudOverlay.TeardownStarted;
            // Use the same scene-valid observation approach as Foe Stats. Do
            // not patch GameOverView initialization or native result callbacks.
            GameOverView? result = null;
            if (profile != null && (resultAnchor || ChainOfCommandModalVisibility.GameOver))
                result = Resources.FindObjectsOfTypeAll<GameOverView>().FirstOrDefault(v =>
                    v != null && v.gameObject.scene.IsValid() && v.gameObject.activeInHierarchy);
            bool onResult = result != null;
            if (onResult && result!.dataIn is { } data)
                RunProfileTracker.ObserveResult(data.Win, RunProfileArchive.ResultWave(data.Win, data.RoundIndex),
                    Il2CppNvizzio.Game.Services.Services.GameRoundService?.IsEndlessMode == true);
            RectTransform? anchor = onResult ? result!.GetComponent<RectTransform>() :
                runActive ? BlueprintBagPrototype.VisibleHand?.layout?.GetComponent<RectTransform>() : null;
            if (profile == null || anchor == null || !anchor.gameObject.activeInHierarchy)
            {
                Detach();
                return;
            }

            if (root == null || attachedAnchor == null || attachedAnchor.Pointer != anchor.Pointer || resultAnchor != onResult)
            {
                Detach();
                Create(anchor, onResult);
            }
            if (root == null || panel == null) return;
            bool visible = !consoleOpen && (onResult
                ? !ChainOfCommandModalVisibility.Settings
                : !ChainOfCommandModalVisibility.IsOpen);
            // Forfeit can leave the pause flag set because it does not use
            // PauseView.ContinueGame. The active result view takes precedence.
            if (onResult && lastResultVisibility != visible)
            {
                lastResultVisibility = visible;
                MelonLogger.Msg($"[Run Profile UI] result visible={visible} pause={ChainOfCommandModalVisibility.Pause} settings={ChainOfCommandModalVisibility.Settings} console={consoleOpen} anchor={anchor.rect.width:F0}x{anchor.rect.height:F0}");
            }
            root.gameObject.SetActive(visible);
            if (onResult && visible) root.SetAsLastSibling();
            if (!visible) return;
            if (profileLabel != null)
                profileLabel.text = onResult && RunProfileTracker.LastScore is { } score ? $"PROFILE  {score.Display}" : "PROFILE";
            NativeUiStyle.Refresh();
            ApplyStyle();
            if (!ReferenceEquals(displayed, profile))
            {
                displayed = profile; open = false; section = 0; count = -1; resetScroll = true;
            }
            panel.gameObject.SetActive(open);
            if (open && count != profile.Entries.Count) Refresh();
        }
        catch (Exception ex)
        {
            next = Time.unscaledTime + 3;
            MelonLogger.Warning("[Run Profile UI] " + ex);
        }
    }

    private void Create(RectTransform anchor, bool onResult)
    {
        attachedAnchor = anchor; resultAnchor = onResult;
        for (int i = anchor.childCount - 1; i >= 0; i--)
        {
            var child = anchor.GetChild(i);
            if (child == null || child.name != "ToolkitRunProfile") continue;
            child.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(child.gameObject);
        }
        NativeUiStyle.Refresh();
        root = Rect(anchor, "ToolkitRunProfile", Vector2.zero, Vector2.one, Vector2.one, Vector2.zero, Vector2.zero);
        root.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        var top = Vector2.one;
        styleRevision = -1; flatLabels.Clear();
        (profileFace, profileLabel) = ButtonAt(root, "PROFILE", top, top, onResult ? new Vector2(-24, -24) : new Vector2(-254, 12), new Vector2(onResult ? 330 : 180, 64), () => { open = !open; count = -1; resetScroll = true; });
        panel = Rect(root, "Panel", top, top, onResult ? Vector2.one : new Vector2(1, 0),
            onResult ? new Vector2(-24, -100) : new Vector2(-64, 88), new Vector2(1070, 740));
        var face = panel.gameObject.AddComponent<Image>(); face.color = new Color(.08f, .08f, .08f, 1);
        panelFace = face;
        NativeUiStyle.ApplyPanel(face);
        title = Label(panel, "Title", "RUN PROFILE", 42, new Vector2(.035f, .87f), new Vector2(.63f, .965f));
        title.alignment = TextAlignmentOptions.MidlineLeft; NativeUiStyle.ApplyHeading(title);
        flatLabels.Add(FlatButton(panel, "COPY", top, new Vector2(-106, -22), new Vector2(150, 50),
            () => { RunProfileClipboard.TryCopy(RunProfileTracker.CopyText); }, true).Label);
        flatLabels.Add(FlatButton(panel, "×", top, new Vector2(-24, -22), new Vector2(68, 50), () => open = false, true).Label);
        tabs.Clear();
        for (int i = 0; i < Tabs.Length; i++)
        {
            int tab = i;
            tabs.Add(FlatButton(panel, Tabs[i], new Vector2(0, 1), new Vector2(36 + i * 337, -94),
                new Vector2(324, 52), () => { section = tab; count = -1; resetScroll = true; Refresh(); }, false));
        }
        var viewport = Rect(panel, "Viewport", new Vector2(.035f, .04f), new Vector2(.965f, .78f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .001f);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.offsetMax = new Vector2(-34, 0);
        content = Rect(viewport, "Content", new Vector2(0, 1), Vector2.one, new Vector2(.5f, 1), Vector2.zero, Vector2.zero);
        content.anchorMax = new Vector2(1, 1);
        scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport; scroll.content = content; scroll.horizontal = false; scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 70;
        var trackRect = Rect(panel, "Scrollbar", new Vector2(.965f, .04f), new Vector2(.965f, .78f),
            new Vector2(1, .5f), Vector2.zero, new Vector2(12, 0));
        var track = trackRect.gameObject.AddComponent<Image>();
        track.color = new Color(.25f, .25f, .25f, 1);
        var area = Rect(trackRect, "SlidingArea", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        var handle = Rect(area, "Handle", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        var handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = new Color(.85f, .85f, .85f, 1);
        scrollbar = trackRect.gameObject.AddComponent<Scrollbar>();
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = handleImage;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        scrollbar.interactable = false;
        wheelPanel = panel;
        panel.gameObject.SetActive(false);
        MelonLogger.Msg(onResult ? "[Run Profile UI] attached to results/Peek view" : "[Run Profile UI] attached to blueprint hand");
    }

    private void ApplyStyle()
    {
        if (styleRevision == NativeUiStyle.Revision) return;
        styleRevision = NativeUiStyle.Revision;
        if (profileFace != null) NativeUiStyle.ApplyButton(profileFace);
        if (panelFace != null) NativeUiStyle.ApplyPanel(panelFace);
        if (profileLabel != null) NativeUiStyle.ApplyHeading(profileLabel);
        if (title != null) NativeUiStyle.ApplyHeading(title);
        foreach (var tab in tabs) if (tab.Label != null) NativeUiStyle.ApplyHeading(tab.Label);
        foreach (var label in flatLabels) if (label != null) NativeUiStyle.ApplyHeading(label);
        count = -1;
    }

    private void Refresh()
    {
        var profile = RunProfileTracker.Current;
        if (profile == null || content == null || title == null || scroll == null) return;
        count = profile.Entries.Count;
        foreach (var row in rows)
            if (row != null) { row.SetActive(false); UnityEngine.Object.Destroy(row); }
        rows.Clear();
        for (int i = 0; i < tabs.Count; i++)
        {
            tabs[i].Face.color = i == section ? new Color(.84f, .84f, .84f, 1) : new Color(.18f, .18f, .18f, 1);
            tabs[i].Label.color = i == section ? Color.black : Muted;
        }
        float position = resetScroll ? 1f : scroll.verticalNormalizedPosition;
        float y = 10;
        float width = Mathf.Max(100, scroll.viewport.rect.width - 24);
        if (section == 0) Overview(profile, ref y, width);
        else if (section == 1) Modifiers(profile, ref y, width);
        else History(profile, ref y, width);
        float height = Mathf.Max(scroll.viewport.rect.height, y + 12);
        content.sizeDelta = new Vector2(0, height);
        Canvas.ForceUpdateCanvases();
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = position;
        if (scrollbar != null)
        {
            bool overflow = height > scroll.viewport.rect.height + 1;
            scrollbar.interactable = overflow;
            scrollbar.gameObject.SetActive(overflow);
        }
        resetScroll = false;
    }

    private static RunProfileEntry? Latest(RunProfile p, string category, string? evidence = null) =>
        p.Entries.LastOrDefault(e => e.Category == category && (evidence == null || e.Evidence == evidence) && (category != "Commander" || (!string.IsNullOrWhiteSpace(e.Value) && e.Value != "none")));

    private static string Value(RunProfileEntry? e) => e == null ? "Not observed" : RunProfile.DisplayValue(e, RunProfileTracker.DisplayName);

    private void Overview(RunProfile p, ref float y, float width)
    {
        Line(p.Seed + "     D" + Value(Latest(p, "Difficulty")), 54, Color.white, ref y, width, true);
        Line(Value(Latest(p, "Commander")), 36, Color.white, ref y, width);
        if (RunProfileTracker.LastScore is { } score)
            Line($"Score ({score.ScoringVersion})  ·  {score.Display} ", 32, Accent, ref y, width);
        Line("Attempt " + p.AttemptId.ToString("N"), 24, Muted, ref y, width);
        Line("Toolkit " + p.ToolkitVersion + "  ·  " + Value(Latest(p, "Ruleset", "configured")), 27, Muted, ref y, width);
        var initial = p.Fingerprint(true);
        var current = p.Fingerprint();
        if (initial == current)
            Line("Config  ·  " + current.Id + (current.Incomplete ? " *" : ""), 24, Muted, ref y, width);
        else
        {
            Line("Config start  ·  " + initial.Id + (initial.Incomplete ? " *" : ""), 24, Muted, ref y, width);
            Line("Config now  ·  " + current.Id + (current.Incomplete ? " *" : ""), 24, Muted, ref y, width);
        }
        if (initial.Incomplete || current.Incomplete)
            Line("* Configuration evidence incomplete", 23, Muted, ref y, width);
        Rule(ref y, width);
        Tiles(p, ref y, width);
        Rule(ref y, width);
        var rules = Latest(p, "Gameplay rules", "configured");
        Heading("GAMEPLAY RULES", ref y, width);
        Line(Value(rules), 31, Color.white, ref y, width);
        var rng = Latest(p, "Corrective RNG");
        Line("Corrective RNG  ·  " + Value(rng), 28, rng?.Value == "active" ? Accent : Muted, ref y, width);
        Line(p.Partial ? "Partial history" : "Observed from run start", 25, Muted, ref y, width);
    }

    private void Tiles(RunProfile p, ref float y, float width)
    {
        Heading("STARTING TILES  ·  REQUESTED", ref y, width);
        var e = Latest(p, "Starting tiles", "configured");
        if (e == null || string.IsNullOrWhiteSpace(e.Value))
        {
            Line(e == null ? "Not observed" : "No overrides configured", 28, Muted, ref y, width);
            return;
        }
        var parsed = new List<StartingTile>();
        foreach (var token in e.Value.Split(','))
        {
            try { parsed.Add(StartingTiles.Parse(token)); }
            catch (ArgumentException) { }
        }
        if (parsed.Count == 0) { Line(e.Value, 28, Muted, ref y, width); return; }
        var row = Row("Tiles", y, width, 100);
        float x = 0;
        foreach (var tile in parsed.OrderBy(t => t.Position))
        {
            var icon = Rect(row, tile.Position.ToString(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, 0), new Vector2(65, 65));
            var bg = icon.gameObject.AddComponent<Image>(); bg.color = new Color(.40f, .34f, .27f, 1); bg.raycastTarget = false;
            var paths = StartingTileVisualPaths.ForPreview(tile);
            Road(icon, new Vector2(.5f, .5f), new Vector2(19, 19));
            if ((paths & CardinalPaths.N) != 0) Road(icon, new Vector2(.5f, .75f), new Vector2(19, 33));
            if ((paths & CardinalPaths.S) != 0) Road(icon, new Vector2(.5f, .25f), new Vector2(19, 33));
            if ((paths & CardinalPaths.E) != 0) Road(icon, new Vector2(.75f, .5f), new Vector2(33, 19));
            if ((paths & CardinalPaths.W) != 0) Road(icon, new Vector2(.25f, .5f), new Vector2(33, 19));
            var caption = Rect(row, "Direction", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -65), new Vector2(95, 30));
            var label = Label(caption, "Label", StartingTilePresets.Format(tile), 25, Vector2.zero, Vector2.one);
            label.alignment = TextAlignmentOptions.MidlineLeft; label.color = Muted;
            x += 130;
        }
        y += 100;
    }

    private static void Road(RectTransform parent, Vector2 center, Vector2 size)
    {
        var r = Rect(parent, "Road", center, center, new Vector2(.5f, .5f), Vector2.zero, size);
        var image = r.gameObject.AddComponent<Image>(); image.color = new Color(.16f, .15f, .14f, 1); image.raycastTarget = false;
    }

    private void Modifiers(RunProfile p, ref float y, float width)
    {
        Heading("ACTIVE / LAST OBSERVED", ref y, width);
        var groups = p.Entries.Where(e => e.Evidence is "configured" or "active snapshot" or "native checkpoint" or "native runtime")
            .Where(e => e.Category != "Frontiers" || e.Evidence == "native runtime" || !p.Entries.Any(x => x.Category == "Frontiers" && x.Evidence == "native runtime"))
            .GroupBy(e => (e.Category, e.Evidence)).Select(g => g.Last())
            .Where(e => e.Category != "Starting tiles" && e.Category != "Ruleset" && e.Category != "Smackabichmob settings" &&
                e.Category != "Requested seed override" && !string.IsNullOrWhiteSpace(e.Value) && e.Value != "off").ToArray();
        foreach (var e in groups)
        {
            Heading(e.Category.ToUpperInvariant(), ref y, width);
            Line(Value(e), 30, Color.white, ref y, width);
        }
        if (groups.Length == 0) Line("No active modifiers observed.", 30, Muted, ref y, width);
        var requested = Latest(p, "Requested seed override");
        if (requested != null && !string.IsNullOrWhiteSpace(requested.Value))
        {
            Heading("REQUESTED SEED", ref y, width);
            Line(requested.Value, 30, Color.white, ref y, width);
        }
    }

    private void History(RunProfile p, ref float y, float width)
    {
        Heading("INTERVENTIONS", ref y, width);
        string interventions = p.FormatSection(2, RunProfileTracker.DisplayName).Replace("\n\n", "\n");
        Line(interventions, 29, Color.white, ref y, width);
        Rule(ref y, width);
        var transitions = p.ConfigurationHistoryLines().ToArray();
        if (transitions.Length > 0)
        {
            Heading("CONFIGURATION FINGERPRINTS", ref y, width);
            foreach (string transition in transitions) Line(transition, 24, Muted, ref y, width);
            Rule(ref y, width);
        }
        Heading("CONFIGURATION CHANGES", ref y, width);
        Line(p.FormatSection(3, RunProfileTracker.DisplayName).Replace("\n\n", "\n"), 29, Color.white, ref y, width);
    }

    private RectTransform Row(string name, float y, float width, float height)
    {
        var r = Rect(content!, name, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -y), new Vector2(width, height));
        rows.Add(r.gameObject); return r;
    }

    private void Line(string value, float size, Color color, ref float y, float width, bool heading = false)
    {
        var r = Row("Line", y, width, size + 10);
        var label = Label(r, "Text", value, size, Vector2.zero, Vector2.one);
        label.richText = false; label.color = color; label.alignment = TextAlignmentOptions.TopLeft;
        if (heading) NativeUiStyle.ApplyHeading(label);
        float height = Mathf.Max(size + 8, label.GetPreferredValues(value, width, 0).y + 6);
        r.sizeDelta = new Vector2(width, height); y += height;
    }

    private void Heading(string value, ref float y, float width) => Line(value, 28, Muted, ref y, width, true);
    private void Rule(ref float y, float width)
    {
        y += 8;
        var r = Row("Divider", y, width, 2);
        var image = r.gameObject.AddComponent<Image>(); image.color = new Color(.28f, .28f, .28f, 1); image.raycastTarget = false;
        y += 14;
    }

    private static (Image Face, TextMeshProUGUI Label) FlatButton(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, Action action, bool right)
    {
        var r = Rect(parent, text, anchor, anchor, new Vector2(right ? 1 : 0, 1), pos, size);
        var face = r.gameObject.AddComponent<Image>(); face.color = new Color(.18f, .18f, .18f, 1);
        var button = r.gameObject.AddComponent<Button>(); button.targetGraphic = face;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener((UnityAction)(() => action()));
        var label = Label(r, "Label", text, 32, Vector2.zero, Vector2.one);
        NativeUiStyle.ApplyHeading(label); return (face, label);
    }

    private static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var rect = new GameObject(name).AddComponent<RectTransform>();
        rect.SetParent(parent, false); rect.anchorMin = min; rect.anchorMax = max; rect.pivot = pivot;
        rect.anchoredPosition = pos; rect.sizeDelta = size; return rect;
    }
    private static TextMeshProUGUI Label(Transform parent, string name, string value, float size, Vector2 min, Vector2 max)
    {
        var text = new GameObject(name).AddComponent<TextMeshProUGUI>();
        text.transform.SetParent(parent, false);
        text.rectTransform.anchorMin = min; text.rectTransform.anchorMax = max;
        text.rectTransform.offsetMin = Vector2.zero; text.rectTransform.offsetMax = Vector2.zero;
        text.text = value; text.fontSize = size; text.color = Color.white;
        text.enableWordWrapping = true; text.raycastTarget = false; text.alignment = TextAlignmentOptions.Center;
        return text;
    }
    private static (Image Face, TextMeshProUGUI Label) ButtonAt(Transform parent, string text, Vector2 min, Vector2 max, Vector2 pos, Vector2 size, Action action, bool right = true)
    {
        var rect = Rect(parent, text, min, max, new Vector2(right ? 1 : 0, pos.y > 0 ? 0 : 1), pos, size);
        var face = rect.gameObject.AddComponent<Image>(); NativeUiStyle.ApplyButton(face);
        var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = face;
        button.onClick.AddListener((UnityAction)(() => action()));
        var label = Label(rect, "Label", text, 32, Vector2.zero, Vector2.one);
        label.color = Color.black; NativeUiStyle.ApplyHeading(label);
        return (face, label);
    }
}
