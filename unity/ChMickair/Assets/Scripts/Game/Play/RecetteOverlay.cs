using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ChMickair.Game.UI;
using ChMickair.Game.UI.Kit;
using ChMickair.Sim.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChMickair.Game.Play
{
    /// <summary>Recette en jeu : Ctrl+Maj+R ouvre un petit panneau de notes (jeu en pause), Ctrl+Maj+P prend une capture.
    /// Lecture seule du jeu ; notes gardées en mémoire et dans persistentDataPath/recette-encours.json ; export dans Documents/ChMickair.</summary>
    public sealed class RecetteOverlay : MonoBehaviour
    {
        [Serializable] class Backup { public List<RecetteNote> notes = new List<RecetteNote>(); public int cap; }

        /// <summary>Vrai tant que le panneau est ouvert : ValleyBootstrap met le jeu en pause et libère le curseur.</summary>
        public static bool IsOpen;
        static readonly List<RecetteNote> Notes = new List<RecetteNote>();
        static int _capCount;
        static bool _loaded;
        static string BackupPath => Path.Combine(Application.persistentDataPath, "recette-encours.json");
        static string CapPath(int n) => Path.Combine(Application.persistentDataPath, "recette-cap-" + n + ".jpg");

        // Liste des tests (StreamingAssets/recette-tests.json, produit par tools/recette_export_json.py).
        [Serializable] class TestsFile { public List<TestSection> sections = new List<TestSection>(); }
        [Serializable] class TestSection { public string titre = ""; public List<TestCase> cas = new List<TestCase>(); }
        [Serializable] class TestCase { public string id = "", titre = "", comment = "", attendu = ""; }
        class TestItem { public string Id, Titre, Comment, Attendu, Sec; public int N, Total; }
        static readonly List<TestItem> Tests = new List<TestItem>();
        static int _cur;
        static bool _testsLoaded;
        const string CurKey = "chmickair.recette.cur";
        TextMeshProUGUI _secLine, _testTitle, _comment, _attendu;
        GameObject _panel;

        ValleyBootstrap _boot;
        Canvas _canvas;
        TMP_InputField _field;
        TextMeshProUGUI _count, _msg;
        string _status = "remark";
        Button _bOk, _bKo, _bWarn;
        int _pendingCap;
        float _fps = 60f, _msgT;

        public static void Create(ValleyBootstrap boot)
        {
            if (!_loaded)
            {
                _loaded = true;
                try
                {
                    if (File.Exists(BackupPath))
                    {
                        var b = JsonUtility.FromJson<Backup>(File.ReadAllText(BackupPath));
                        if (b != null) { Notes.AddRange(b.notes); _capCount = b.cap; }
                    }
                }
                catch (Exception) { }
            }
            if (!_testsLoaded) LoadTests();
            var go = new GameObject("RecetteOverlay");
            go.AddComponent<RecetteOverlay>()._boot = boot;
        }

        void Awake()
        {
            var cgo = new GameObject("RecetteCanvas");
            cgo.transform.SetParent(transform, false);
            _canvas = cgo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 40;
            var sc = cgo.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = UiTheme.RefSize;
            cgo.AddComponent<GraphicRaycaster>();
            Build(cgo.transform);
            _canvas.enabled = false;
        }

        void OnDestroy() { IsOpen = false; }

        static void LoadTests()
        {
            _testsLoaded = true;
            try
            {
                string path = Path.Combine(Application.streamingAssetsPath, "recette-tests.json");
                if (!File.Exists(path)) return;
                var f = JsonUtility.FromJson<TestsFile>(File.ReadAllText(path));
                if (f == null) return;
                foreach (var s in f.sections)
                    for (int i = 0; i < s.cas.Count; i++)
                    {
                        var c = s.cas[i];
                        Tests.Add(new TestItem { Id = c.id, Titre = c.titre, Comment = c.comment, Attendu = c.attendu, Sec = s.titre, N = i + 1, Total = s.cas.Count });
                    }
                _cur = Mathf.Clamp(PlayerPrefs.GetInt(CurKey, 0), 0, Math.Max(0, Tests.Count - 1));
            }
            catch (Exception) { Tests.Clear(); }
        }

        void Build(Transform root)
        {
            var tl = new Vector2(0f, 1f);
            var tr = new Vector2(1f, 1f);
            bool hasTests = Tests.Count > 0;
            _panel = UiKit.Panel(root, "Recette", tr, tr, new Vector2(-24f, -24f), new Vector2(560f, hasTests ? 790f : 490f), 0.95f).gameObject;
            var p = _panel.transform;
            UiKit.Label(p, "Titre", Loc.Get("RECETTE_TITLE"), 26f, UiKit.Gold, TextAlignmentOptions.TopLeft, tl, tl, new Vector2(16f, -12f), new Vector2(528f, 34f));
            if (hasTests) BuildTests(p, tl);
            // Bloc des notes libres, décalé sous le bloc des tests (si présent).
            var nb = new GameObject("Notes", typeof(RectTransform));
            nb.transform.SetParent(p, false);
            var nrt = (RectTransform)nb.transform;
            nrt.anchorMin = tl; nrt.anchorMax = tl; nrt.pivot = tl;
            nrt.anchoredPosition = new Vector2(0f, hasTests ? -308f : 0f);
            nrt.sizeDelta = new Vector2(560f, 500f);
            var n = nb.transform;
            _bOk = UiKit.Button(n, Loc.Get("RECETTE_OK"), 22f, tl, tl, new Vector2(16f, -54f), new Vector2(140f, 44f), () => SetStatus("ok"));
            _bKo = UiKit.Button(n, Loc.Get("RECETTE_KO"), 22f, tl, tl, new Vector2(170f, -54f), new Vector2(150f, 44f), () => SetStatus("problem"));
            _bWarn = UiKit.Button(n, Loc.Get("RECETTE_WARN"), 22f, tl, tl, new Vector2(334f, -54f), new Vector2(130f, 44f), () => SetStatus("remark"));
            UiKit.Label(n, "Q", Loc.Get("RECETTE_QUESTION"), 20f, UiKit.Soft, TextAlignmentOptions.TopLeft, tl, tl, new Vector2(16f, -110f), new Vector2(528f, 28f));
            _field = PilotCreation.MakeNameField(nrt, new Vector2(16f, -142f), new Vector2(528f, 110f), Loc.Get("RECETTE_PLACEHOLDER"));
            _field.characterLimit = 2000;
            _field.lineType = TMP_InputField.LineType.MultiLineNewline;
            _field.textComponent.enableWordWrapping = true;
            _field.textComponent.alignment = TextAlignmentOptions.TopLeft;
            _field.textComponent.fontSize = 20f;
            ((TMP_Text)_field.placeholder).enableWordWrapping = true;
            ((TMP_Text)_field.placeholder).alignment = TextAlignmentOptions.TopLeft;
            ((TMP_Text)_field.placeholder).fontSize = 20f;
            UiKit.Button(n, Loc.Get("RECETTE_ADD"), 22f, tl, tl, new Vector2(16f, -274f), new Vector2(260f, 46f), AddNote);
            UiKit.Button(n, Loc.Get("RECETTE_EXPORT"), 22f, tl, tl, new Vector2(290f, -274f), new Vector2(174f, 46f), Export);
            _count = UiKit.Label(n, "Compteur", "", 20f, UiKit.Soft, TextAlignmentOptions.TopLeft, tl, tl, new Vector2(16f, -332f), new Vector2(528f, 26f));
            _msg = UiKit.Label(n, "Message", "", 18f, UiKit.Gold, TextAlignmentOptions.TopLeft, tl, tl, new Vector2(16f, -360f), new Vector2(528f, 60f));
            _msg.enableWordWrapping = true;
            var help = UiKit.Label(n, "Aide", Loc.Get("RECETTE_HELP"), 16f, UiKit.Muted, TextAlignmentOptions.BottomLeft, tl, tl, new Vector2(16f, -424f), new Vector2(528f, 40f));
            help.enableWordWrapping = true;
            SetStatus("remark");
            ShowTest();
        }

        // Bloc du test courant, en haut du panneau.
        void BuildTests(Transform p, Vector2 tl)
        {
            _secLine = UiKit.Label(p, "Section", "", 18f, UiKit.Soft, TextAlignmentOptions.TopLeft, tl, tl, new Vector2(16f, -46f), new Vector2(528f, 26f));
            _testTitle = UiKit.Label(p, "TestTitre", "", 22f, UiKit.Gold, TextAlignmentOptions.TopLeft, tl, tl, new Vector2(16f, -74f), new Vector2(528f, 58f));
            _comment = UiKit.Label(p, "TestComment", "", 18f, UiKit.Soft, TextAlignmentOptions.TopLeft, tl, tl, new Vector2(16f, -136f), new Vector2(528f, 92f));
            _attendu = UiKit.Label(p, "TestAttendu", "", 18f, UiKit.Soft, TextAlignmentOptions.TopLeft, tl, tl, new Vector2(16f, -232f), new Vector2(528f, 70f));
            foreach (var t in new[] { _secLine, _testTitle, _comment, _attendu }) t.enableWordWrapping = true;
            UiKit.Button(p, "◀ Précédent", 18f, tl, tl, new Vector2(16f, -306f), new Vector2(170f, 40f), () => Go(_cur - 1));
            UiKit.Button(p, "Suivant ▶", 18f, tl, tl, new Vector2(196f, -306f), new Vector2(170f, 40f), () => Go(_cur + 1));
            UiKit.Button(p, "Section suivante", 18f, tl, tl, new Vector2(376f, -306f), new Vector2(168f, 40f), NextSection);
        }

        void Go(int i)
        {
            if (Tests.Count == 0) return;
            _cur = Mathf.Clamp(i, 0, Tests.Count - 1);
            try { PlayerPrefs.SetInt(CurKey, _cur); } catch (Exception) { }
            ShowTest();
        }

        void NextSection()
        {
            if (Tests.Count == 0) return;
            string sec = Tests[_cur].Sec;
            for (int i = _cur + 1; i < Tests.Count; i++)
                if (Tests[i].Sec != sec) { Go(i); return; }
        }

        void ShowTest()
        {
            if (_secLine == null || Tests.Count == 0) return;
            var t = Tests[_cur];
            _secLine.text = t.Sec + " › Test " + t.N + "/" + t.Total;
            _testTitle.text = t.Titre;
            _comment.text = "Comment tester : " + t.Comment;
            _attendu.text = "Attendu : " + t.Attendu;
        }

        void SetStatus(string s)
        {
            _status = s;
            Widgets.ToggleStyle(_bOk, s == "ok");
            Widgets.ToggleStyle(_bKo, s == "problem");
            Widgets.ToggleStyle(_bWarn, s == "remark");
        }

        void Say(string s) { _msg.text = s; _msgT = 8f; }
        void RefreshCount() { _count.text = Loc.F("RECETTE_COUNT", Notes.Count); }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0f) _fps = Mathf.Lerp(_fps, 1f / dt, 0.02f);
            if (_msgT > 0f) { _msgT -= dt; if (_msgT <= 0f) _msg.text = ""; }
            var kb = Keyboard.current;
            if (kb == null) return;
            // Mac : Ctrl (control) OU Cmd (⌘) + Maj — sur Mac on presse naturellement Cmd.
            bool mod = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed || kb.leftCommandKey.isPressed || kb.rightCommandKey.isPressed;
            bool cs = mod && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            if (cs && kb.rKey.wasPressedThisFrame) { if (IsOpen) Close(); else Open(); }
            if (cs && kb.pKey.wasPressedThisFrame) StartCoroutine(Capture());
            if (IsOpen && _boot.Hud != null && _boot.Hud.MenuOpen) Close();   // le menu pause ou la carte prend la main
        }

        void Open()
        {
            if (_boot.Hud != null && _boot.Hud.Modal) return;
            IsOpen = true;
            _canvas.enabled = true;
            RefreshCount();
        }

        void Close()
        {
            IsOpen = false;
            _canvas.enabled = false;
            if (_field != null && _field.isFocused) _field.DeactivateInputField();
        }

        IEnumerator Capture()
        {
            bool wasOpen = IsOpen;
            _canvas.enabled = false;
            yield return new WaitForEndOfFrame();
            var full = ScreenCapture.CaptureScreenshotAsTexture();
            _canvas.enabled = wasOpen;
            if (full == null) yield break;
            int w = full.width, h = full.height;
            float k = Mathf.Min(1f, 1280f / Mathf.Max(w, h));
            int tw = Mathf.Max(1, Mathf.RoundToInt(w * k)), th = Mathf.Max(1, Mathf.RoundToInt(h * k));
            var rt = RenderTexture.GetTemporary(tw, th, 0);
            Graphics.Blit(full, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var small = new Texture2D(tw, th, TextureFormat.RGB24, false);
            small.ReadPixels(new Rect(0, 0, tw, th), 0, 0);
            small.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            byte[] jpg = small.EncodeToJPG(85);
            Destroy(full);
            Destroy(small);
            _capCount++;
            try { File.WriteAllBytes(CapPath(_capCount), jpg); } catch (Exception) { }
            if (wasOpen && Notes.Count > 0 && Notes[Notes.Count - 1].Capture == 0) Notes[Notes.Count - 1].Capture = _capCount;   // panneau ouvert : va à la dernière note
            else _pendingCap = _capCount;
            SaveBackup();
            if (_msg != null) Say(Loc.Get("RECETTE_CAPTURE"));
            if (!wasOpen && _boot.Hud != null) _boot.Hud.Message(Loc.Get("RECETTE_CAPTURE"), 2f);
        }

        void AddNote()
        {
            string text = _field.text.Trim();
            if (text.Length == 0 && _pendingCap == 0) return;
            var t = Tests.Count > 0 ? Tests[_cur] : null;
            Notes.Add(new RecetteNote { Status = _status, Text = text, Context = ContextLines(), Capture = _pendingCap,
                TestId = t != null ? t.Id : "", TestRef = t != null ? t.Sec + " › " + t.Titre : "" });
            _pendingCap = 0;
            _field.text = "";
            SaveBackup();
            RefreshCount();
            Say(Loc.Get("RECETTE_ADDED"));
        }

        string ContextLines()
        {
            var sb = new StringBuilder();
            var inv = CultureInfo.InvariantCulture;
            void L(string k, string v) { if (!string.IsNullOrEmpty(v)) sb.Append(k).Append(" : ").Append(v).Append('\n'); }
            try { L("Date", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", inv)); } catch (Exception) { }
            try { L("Build", Application.version + " (" + TitleScreen.BuildDate + ")"); } catch (Exception) { }
            try
            {
                var w = _boot.Weather;
                if (w != null)
                {
                    float h = w.Hour();
                    L("Heure du jeu", ((int)h).ToString("00") + ":" + ((int)((h % 1f) * 60f)).ToString("00"));
                    L("Météo", w.Preset.Id);
                }
            }
            catch (Exception) { }
            try
            {
                L("Mode", _boot.CurrentMode == ValleyBootstrap.PlayMode.Glider ? "en vol" : "à pied");
                var pos = _boot.PlayerPosition;
                L("Position", pos.X.ToString("F0", inv) + ", " + pos.Z.ToString("F0", inv));
                L("Altitude", pos.Y.ToString("F0", inv) + " m");
            }
            catch (Exception) { }
            L("IPS", _fps.ToString("F0", inv));
            return sb.ToString();
        }

        void SaveBackup()
        {
            try { File.WriteAllText(BackupPath, JsonUtility.ToJson(new Backup { notes = Notes, cap = _capCount })); } catch (Exception) { }
        }

        void Export()
        {
            if (Notes.Count == 0) { Say(Loc.Get("RECETTE_EMPTY")); return; }
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ChMickair",
                    "recette-" + DateTime.Now.ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture));
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "recette.md"), RecetteNotes.ToMarkdown("Recette Ch'Mickair " + Application.version, Notes), new UTF8Encoding(false));
                foreach (var n in Notes)
                    if (n.Capture > 0 && File.Exists(CapPath(n.Capture))) File.Copy(CapPath(n.Capture), Path.Combine(dir, RecetteNotes.CaptureName(n.Capture)), true);
                Say(Loc.F("RECETTE_EXPORTED", dir));
                Application.OpenURL(new Uri(dir).AbsoluteUri);
            }
            catch (Exception e) { Say(e.Message); }
        }
    }
}
