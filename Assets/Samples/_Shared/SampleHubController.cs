using System.Collections.Generic;
using KhrCharacterDebug;
using Samples.Shared.SemanticDebug;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityGLTF;
using UnityGLTF.KhrCharacter;

namespace Samples.Shared
{
    /// <summary>
    /// Hub / launcher screen. Builds a panel with a plugin-status banner (red when the KHR Character plugins are
    /// disabled) and one launch button per registered demo scene. Scenes load by name through the SceneManager, so
    /// they must be in Build Settings (run the Build Sample Scenes tool first).
    /// </summary>
    public class SampleHubController : MonoBehaviour
    {
        public const string TooLarge = "Too large for this window";

        private Button[] _sizeButtons = new Button[0];
        private Vector2 _sizeScreen;

        /// <summary>The Hub card.</summary>
        public DemoUiBuilder Ui { get; private set; }

        /// <summary>One button per offered UI size (<see cref="UiScale.Offered"/>), in order.</summary>
        public IReadOnlyList<Button> UiSizeButtons => _sizeButtons;

        /// <summary>Names the sizes that do not fit the window; hidden while every size fits.</summary>
        public Text UiSizeNote { get; private set; }

        public bool IsUiSizeSelected(int index) => index >= 0 && index < _sizeButtons.Length && DemoUiBuilder.IsSelected(_sizeButtons[index]);

        private void Start()
        {
            var ui = DemoUiBuilder.Create("KHR Character Samples");
            Ui = ui;
            ui.AddLabel("Community example: the Khronos KHR_character / avatar glTF extensions via UnityGLTF.");

            bool pluginsOn = PluginsEnabled();
            var banner = ui.AddLabel(pluginsOn
                ? "KHR Character plugins: ENABLED."
                : "KHR Character plugins are DISABLED - run Assets > UnityGLTF > KHR Character > Enable Plugins.");
            banner.color = pluginsOn ? new Color(0.4f, 0.9f, 0.45f) : new Color(0.95f, 0.4f, 0.4f);

            CharacterPicker.AddPicker(ui, CharacterPicker.Selected, null);
            ui.AddLabel($"Demos load the picked character instead of their own; \"{CharacterPicker.DefaultLabel}\" restores theirs.");

            ui.AddSection("Semantic debug");
            ui.AddToggle("Semantic debug tools", on => SemanticDebugMode.Enabled = on, SemanticDebugMode.Enabled);
            ui.AddChipRow(new[] { DebugClass.File, DebugClass.SpecCalc, DebugClass.Derived, DebugClass.Policy, DebugClass.Violation });
            ui.AddLabel("In the file · spec formula · made by Unity · chosen by this app · does not obey a spec MUST. " +
                        "Tab opens the Debug panel in a demo, also when the switch is off. H hides it with the rest of the UI.");

            ui.AddSection("Demos");
            foreach (var demo in DemoCatalog.HubDemos)
            {
                string sceneName = demo.SceneName;
                ui.AddButton(demo.Title, () => Launch(sceneName));
            }

            AddUiSizeRow(ui);

            ui.AddLabel(Caveats.Line(Caveat.Draft));
        }

        // "UI size: 100% | 115% | 125%". A size that needs the layout's rail or overlay at this window size is dimmed;
        // a smaller window never changes the picked size.
        private void AddUiSizeRow(DemoUiBuilder ui)
        {
            var captions = new List<string>();
            foreach (float scale in UiScale.Offered) captions.Add(UiScale.Label(scale));
            _sizeButtons = ui.AddButtonRow("UI size", captions, i =>
            {
                UiScale.Value = UiScale.Offered[i];
                MarkSelectedSize();
            });
            UiSizeNote = ui.AddLabel(TooLarge);
            MarkSelectedSize();
            RefreshUiSizes(Screen.width, Screen.height);
        }

        private void MarkSelectedSize()
        {
            for (int i = 0; i < _sizeButtons.Length; i++)
                DemoUiBuilder.SetSelected(_sizeButtons[i], Mathf.Approximately(UiScale.Offered[i], UiScale.Value));
        }

        /// <summary>Dims every UI size that does not fit a window of <paramref name="screenWidth"/> x
        /// <paramref name="screenHeight"/> pixels and names them in the note.</summary>
        public void RefreshUiSizes(float screenWidth, float screenHeight)
        {
            _sizeScreen = new Vector2(screenWidth, screenHeight);
            var tooLarge = new List<string>();
            for (int i = 0; i < _sizeButtons.Length; i++)
            {
                bool fits = PanelLayout.ScaleFits(screenWidth, screenHeight, UiScale.Offered[i]);
                KhrDebugTheme.SetDimmed(_sizeButtons[i], !fits);
                if (!fits) tooLarge.Add(UiScale.Label(UiScale.Offered[i]));
            }
            if (UiSizeNote == null) return;
            UiSizeNote.text = $"{TooLarge}: {string.Join(", ", tooLarge)}";
            UiSizeNote.transform.parent.gameObject.SetActive(tooLarge.Count > 0);
        }

        private void Update()
        {
            var screen = new Vector2(Screen.width, Screen.height);
            if (screen != _sizeScreen) RefreshUiSizes(screen.x, screen.y);
        }

        private static bool PluginsEnabled()
        {
            var settings = GLTFSettings.GetOrCreateSettings();
            if (settings == null) return false;

            bool import = false;
            if (settings.ImportPlugins != null)
                foreach (var plugin in settings.ImportPlugins)
                    if (plugin is KhrCharacterImportPlugin && plugin.Enabled) import = true;

            bool export = false;
            if (settings.ExportPlugins != null)
                foreach (var plugin in settings.ExportPlugins)
                    if (plugin is KhrCharacterExportPlugin && plugin.Enabled) export = true;

            return import && export;
        }

        private static void Launch(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return;
            if (Application.CanStreamedLevelBeLoaded(sceneName))
                SceneManager.LoadScene(sceneName);
            else
                Debug.LogWarning($"[Samples] Scene '{sceneName}' is not in Build Settings; run Build Sample Scenes first.");
        }
    }
}
