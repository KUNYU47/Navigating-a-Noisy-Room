using UnityEngine;

namespace NoisyRoom
{
    /// The persistent left side panel in the lounge: Objectives on top, Notes below (each collapsible;
    /// O hides / shows the whole panel). The top-down camera is framed to the right of the panel, so it
    /// only ever covers the dance-floor side, never a conversation, the case board or the player's path.
    ///
    /// Notes: N (or a click in the box) starts typing; Enter adds the line and stops typing,
    /// Esc or a click in the room stops typing too. While typing, walking and hotkeys are off but the conversations keep playing.
    /// Every line starts with the loop time [m:ss]; clicking it jumps the conversations there (the player
    /// stays put). Bookmarks (B) and marks (M) add lines too. Lines can be edited (click the text) or
    /// deleted (x); max 40 lines; "Clear" asks first. Notes stay for the session and go to the session log.
    public class SidePanel : MonoBehaviour
    {
        public static SidePanel Instance { get; private set; }
        string draft = "";
        int editing = -1; string editText = "";
        bool confirmClear, focusDraft, focusEdit;
        int caretToEnd;   // frames left in which the caret is put at the end (IMGUI selects all the text on focus)
        Vector2 scroll;
        GameFlow flow;
        int lastCount;

        void Awake() { Instance = this; flow = GetComponent<GameFlow>(); }

        /// N: start typing a new note (optionally pre-filled).
        public void StartTyping(string prefill = null)
        {
            CommitEdit();
            Settings.PanelOpen = true; Settings.NotesOpen = true;
            if (prefill != null && draft.Trim().Length == 0) draft = prefill;   // never overwrite an unfinished note
            focusDraft = true; caretToEnd = 3;
            Ui.Typing = true;
            SessionLog.Event("typing", "on");
        }

        /// Saves the note line being edited (a click elsewhere, Enter, N...). Esc cancels instead. An emptied line keeps its text.
        void CommitEdit()
        {
            if (editing >= 0 && editText.Trim().Length > 0) Notes.Edit(editing, editText.Trim());
            editing = -1; focusEdit = false;
        }

        /// Leaves the text boxes; an unfinished line edit is saved.
        public void StopTyping()
        {
            CommitEdit();
            if (Ui.Typing) { Ui.TypingEndFrame = Time.frameCount; SessionLog.Event("typing", "off"); }
            Ui.Typing = false; editing = -1; focusDraft = focusEdit = false;
            GUIUtility.keyboardControl = 0;
        }

        void LateUpdate() => FrameCamera();

        float framedFor = -1, framedScale = -1;
        /// Fits the lounge (x -0.3..16.4, doc y -0.5..10.5) into the screen area right of the panel and
        /// between the top status line and the timeline, with a small margin for the CRT bezel.
        void FrameCamera()
        {
            var cam = Ui.Cam;
            if (cam == null || !cam.orthographic) return;
            float key = Screen.width * 10000f + Screen.height;
            if (key == framedFor && framedScale == Ui.Scale) return;
            framedFor = key; framedScale = Ui.Scale;
            float s = Ui.Scale;
            float left = Ui.PanelWidth * s + 12 * s, right = Screen.width - 16 * s;
            float top = Ui.TopBar * s, bottom = Screen.height - Ui.BottomBar * s;
            float availW = (right - left) * 0.96f, availH = (bottom - top) * 0.96f;   // CRT curvature margin
            const float x0 = -0.3f, x1 = 16.4f, y0 = -0.5f, y1 = 10.5f;
            float ppm = Mathf.Min(availW / (x1 - x0), availH / (y1 - y0));
            cam.orthographicSize = Screen.height / (2f * ppm);
            float regionCX = (left + right) / 2, regionCY = (top + bottom) / 2;       // screen px, y from the top
            float cx = (x0 + x1) / 2 - (regionCX - Screen.width / 2f) / ppm;
            float cz = -(y0 + y1) / 2 + (regionCY - Screen.height / 2f) / ppm;
            var p = cam.transform.position;
            cam.transform.position = new Vector3(cx, p.y, cz);
        }

        void OnGUI()
        {
            if (flow == null || flow.state != GameFlow.State.Lounge) return;
            Ui.Canvas();
            GUI.depth = 8;
            // Tab is the notebook key: keep IMGUI from also using it to move the focus into the note box
            var ev = Event.current;
            if (ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Tab || ev.character == '\t')) ev.Use();
            float w = Ui.PanelWidth - 8, x = 8, y = Ui.TopBar;
            if (!Settings.PanelOpen)
            {
                if (GUI.Button(new Rect(x, y, 170, RetroStyle.ButtonH), "Objectives (O)", RetroStyle.ButtonSmall)) Settings.PanelOpen = true;
                return;
            }
            var r = new Rect(x, y, w, Ui.H - y - 12);
            GUI.Box(r, GUIContent.none, RetroStyle.PanelBox);
            GUILayout.BeginArea(new Rect(r.x + 12, r.y + 10, r.width - 24, r.height - 20));

            // ---- objectives ----
            GUILayout.BeginHorizontal();
            GUILayout.Label("OBJECTIVES", RetroStyle.Heading2, GUILayout.Width(170));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Hide (O)", RetroStyle.LineButton, GUILayout.Width(76), GUILayout.Height(28))) { Settings.PanelOpen = false; StopTyping(); }
            GUILayout.EndHorizontal();
            var obj = Objectives.Instance;
            if (obj != null)
                foreach (var row in obj.Rows())
                {
                    GUILayout.BeginHorizontal();
                    if (row.sub) GUILayout.Space(22);
                    GUILayout.Label(row.done ? "[x]" : "[ ]", RetroStyle.Check, GUILayout.Width(34));
                    GUILayout.Label(row.text, row.done ? RetroStyle.Small : RetroStyle.Line);
                    GUILayout.EndHorizontal();
                }
            GUILayout.Space(RetroStyle.S3);

            // ---- notes ----
            GUILayout.BeginHorizontal();
            GUILayout.Label($"NOTES {Notes.Lines.Count,2}/{Notes.Max}", RetroStyle.Heading2, GUILayout.Width(170));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Settings.NotesOpen ? "Fold" : "Open", RetroStyle.LineButton, GUILayout.Width(64), GUILayout.Height(28)))
            {
                Settings.NotesOpen = !Settings.NotesOpen;
                StopTyping();   // the box is gone: never leave the hotkeys off
            }
            GUILayout.EndHorizontal();
            if (Settings.NotesOpen) DrawNotes(r.width - 24);
            GUILayout.EndArea();

            // a click in the room leaves typing
            var e = Event.current;
            if (Ui.Typing && e.type == EventType.MouseDown && (editing >= 0 || !r.Contains(e.mousePosition))) StopTyping();   // free clicks only: controls have used theirs
        }

        void DrawNotes(float width)
        {
            var e = Event.current;
            // Esc leaves the box without adding the line or saving an edit. Done here, inside OnGUI: clearing the
            // focus from Update() does not stick.
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape && Ui.Typing)
            {
                editing = -1;   // cancel the edit
                StopTyping();
                GUI.FocusControl(null);
                e.Use();
            }
            // Enter adds the line (checked before the text field eats the key)
            bool enter = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
            if (enter && GUI.GetNameOfFocusedControl() == "draft")
            {
                if (Notes.Add(draft)) draft = "";
                e.Use();
                StopTyping();   // Enter adds the note and leaves the box, back to walking and hotkeys
            }
            if (enter && GUI.GetNameOfFocusedControl() == "edit" && editing >= 0)
            {
                e.Use();
                StopTyping();
            }
            bool typing = Ui.Typing;   // two rows either way, so the layout never changes mid-event
            RetroStyle.KeyRow(typing ? "Enter" : "N", typing ? "add the note" : "note", typing ? 84 : 0, RetroStyle.Small);
            RetroStyle.KeyRow(typing ? "Esc" : "B", typing ? "leave the box" : "bookmark", typing ? 84 : 0, RetroStyle.Small);
            GUI.SetNextControlName("draft");
            draft = GUILayout.TextField(draft, 200, RetroStyle.Notes, GUILayout.Width(width), GUILayout.MinHeight(34));
            if (focusDraft) { GUI.FocusControl("draft"); focusDraft = false; }
            string focused = GUI.GetNameOfFocusedControl();
            if (focused == "draft" && editing >= 0 && e.type == EventType.Repaint && !focusEdit) CommitEdit();   // moved to the other box
            if (e.type == EventType.Repaint && !focusEdit) Ui.Typing = focused == "draft" || focused == "edit";

            if (caretToEnd > 0 && e.type == EventType.Repaint && (focused == "draft" || focused == "edit"))
            {
                caretToEnd--;
                if (GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl) is TextEditor te)
                    te.cursorIndex = te.selectIndex = (focused == "draft" ? draft : editText).Length;
            }

            scroll = GUILayout.BeginScrollView(scroll, false, false, GUILayout.ExpandHeight(true));
            if (Notes.Lines.Count != lastCount) { if (Notes.Lines.Count > lastCount) scroll.y = 1e6f; lastCount = Notes.Lines.Count; }
            for (int i = 0; i < Notes.Lines.Count; i++)
            {
                var l = Notes.Lines[i];
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Ui.Fmt(l.t), RetroStyle.LineButton, GUILayout.Width(52), GUILayout.Height(26)))
                    Ui.JumpTo(l.t, "note");
                bool editRow = editing == i;   // an edit can end inside this loop
                if (editRow)
                {
                    GUI.SetNextControlName("edit");
                    editText = GUILayout.TextField(editText, 200, RetroStyle.Notes, GUILayout.Width(width - 52 - 34 - 24));
                    if (focusEdit) { GUI.FocusControl("edit"); focusEdit = false; }
                }
                else if (GUILayout.Button(l.text, RetroStyle.Line, GUILayout.Width(width - 52 - 34 - 24)))
                {
                    CommitEdit();
                    editing = i; editText = l.text; Ui.Typing = true;
                    focusEdit = true; caretToEnd = 3;   // the box does not exist yet: focus it when it is drawn
                }
                if (GUILayout.Button("x", RetroStyle.LineButton, GUILayout.Width(26), GUILayout.Height(26)))
                {
                    if (editing == i) editing = -1; else CommitEdit();
                    Notes.Delete(i);
                    GUILayout.EndHorizontal();
                    break;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            if (!confirmClear)
            {
                if (RetroStyle.Btn("Clear notes", RetroStyle.ButtonSmall, Notes.Lines.Count > 0, GUILayout.Height(34))) confirmClear = true;
            }
            else
            {
                GUILayout.Label("Clear all?", RetroStyle.Small, GUILayout.Width(84));
                if (GUILayout.Button("Yes", RetroStyle.ButtonSmall, GUILayout.Height(34))) { Notes.Clear(); confirmClear = false; editing = -1; }
                if (GUILayout.Button("No", RetroStyle.ButtonSmall, GUILayout.Height(34))) confirmClear = false;
            }
            GUILayout.EndHorizontal();
        }

        /// For tests: start editing a line, as a click on it does, and change its text.
        public void EditNote(int i, string text) { CommitEdit(); editing = i; editText = text; Ui.Typing = true; focusEdit = true; caretToEnd = 3; }

        /// For tests: add a typed note as if the player wrote it.
        public void TypeNote(string text) { draft = text; if (Notes.Add(draft)) draft = ""; }
    }
}
