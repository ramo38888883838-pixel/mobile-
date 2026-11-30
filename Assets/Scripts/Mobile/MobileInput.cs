using UnityEngine;

// KOLA CIKOLATA - Mobil dokunmatik kontroller (sadece kisisel kullanim).
// Sahneye eklemek GEREKMEZ: oyun acilirken kendi kendine olusur.
// Sol taraf = joystick, sag taraf = kamera (surukle), sag altta buyuk tuslar.
public class MobileInput : MonoBehaviour
{
    // ---- Oyun kodunun okudugu degerler ----
    public static Vector2 MoveAxis;      // x: sag/sol, y: ileri/geri  (-1..1)
    public static float LookX;           // Input.GetAxis("Mouse X") yerine
    public static bool Active { get; private set; }

    static bool[] actions = new bool[13];
    static bool yesPressed, noPressed, anyTouchDown, submitPressed;
    public static bool InteractDown;     // tek kare
    public static bool GetAction(InputAction a) { return Active && actions[(int)a]; }
    public static bool YesDown { get { return yesPressed; } }
    public static bool NoDown { get { return noPressed; } }
    public static bool AnyTouchDown { get { return anyTouchDown; } }

    // Oyun scriptleri bunlari doldurur
    public static GameControllerScript Gc;
    public static MathGameScript Math;
    public static bool MathActive;

    public static bool IsMobile
    {
        get
        {
#if UNITY_EDITOR
            return ForceInEditor;
#else
            return Application.isMobilePlatform;
#endif
        }
    }
    public static bool ForceInEditor = false; // true yaparsan editorde de gorunur (mouse ile calismaz, Device Simulator kullan)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (!IsMobile) return;
        var go = new GameObject("MobileInput");
        DontDestroyOnLoad(go);
        go.AddComponent<MobileInput>();
        Input.multiTouchEnabled = true;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Screen.orientation = ScreenOrientation.LandscapeLeft;
        Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
        Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
        Screen.orientation = ScreenOrientation.AutoRotation;
        Application.targetFrameRate = 60;
    }

    // ---- ic durum ----
    class Btn
    {
        public string label; public InputAction? action; public Rect rect; public bool hold; public int finger = -1;
        public System.Action onTap;
    }

    Texture2D circle, ring, square;
    int stickFinger = -1, lookFinger = -1;
    Vector2 stickOrigin, stickPos, lastLookPos;
    Btn[] buttons;
    float u;                    // olcu birimi
    PlayerScript player;
    float findTimer;
    string mathText = "";

    void Awake()
    {
        circle = MakeCircle(128, false);
        ring = MakeCircle(128, true);
        square = new Texture2D(1, 1); square.SetPixel(0, 0, Color.white); square.Apply();
        Active = true;
    }

    Texture2D MakeCircle(int s, bool outline)
    {
        var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        float r = s / 2f;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(r, r));
                float a = outline ? Mathf.Clamp01(1f - Mathf.Abs(d - (r - 4f)) / 3f) : Mathf.Clamp01(r - d);
                t.SetPixel(x, y, new Color(1, 1, 1, a));
            }
        t.Apply();
        return t;
    }

    void Layout()
    {
        u = Mathf.Min(Screen.width, Screen.height) / 100f;
        float W = Screen.width, H = Screen.height;
        float big = 17f * u, mid = 13f * u, sm = 10f * u, pad = 3f * u;
        buttons = new Btn[]
        {
            // sag alt: buyuk tuslar
            new Btn{label="ETKILESIM", action=InputAction.Interact, rect=new Rect(W-pad-big, H-pad-big, big, big)},
            new Btn{label="ESYA KULLAN", action=InputAction.UseItem, rect=new Rect(W-pad*2-big-mid, H-pad-mid, mid, mid)},
            new Btn{label="KOS", action=InputAction.Run, hold=true, rect=new Rect(W-pad-mid, H-pad*2-big-mid, mid, mid)},
            new Btn{label="ARKAYA\nBAK", action=InputAction.LookBehind, rect=new Rect(W-pad*2-big-mid, H-pad*2-mid-mid, mid, mid)},
            // ust orta: esya slotlari
            new Btn{label="1", action=InputAction.Slot0, rect=new Rect(W/2-sm*1.6f, pad, sm, sm)},
            new Btn{label="2", action=InputAction.Slot1, rect=new Rect(W/2-sm*0.5f, pad, sm, sm)},
            new Btn{label="3", action=InputAction.Slot2, rect=new Rect(W/2+sm*0.6f, pad, sm, sm)},
            // ust sag: duraklat
            new Btn{label="II", action=InputAction.PauseOrCancel, rect=new Rect(W-pad-sm, pad, sm, sm)},
        };
    }

    void Update()
    {
        for (int i = 0; i < actions.Length; i++) actions[i] = false;
        yesPressed = noPressed = anyTouchDown = submitPressed = false;
        InteractDown = false;
        MoveAxis = Vector2.zero; LookX = 0f;
        if (buttons == null || u != Mathf.Min(Screen.width, Screen.height) / 100f) Layout();

        findTimer -= Time.unscaledDeltaTime;
        if (findTimer <= 0f) { findTimer = 1f; player = FindObjectOfType<PlayerScript>(); if (player == null) { Gc = null; } }

        bool inGame = player != null && Gc != null;
        bool paused = inGame && Gc.IsPaused;
        bool learning = inGame && Gc.IsLearning;

        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);
            Vector2 p = new Vector2(t.position.x, Screen.height - t.position.y); // GUI koordinati
            if (t.phase == TouchPhase.Began) anyTouchDown = true;
            ProcessTouch(t.fingerId, p, t.phase, inGame && !paused && !learning, paused, learning);
        }
        ApplyActions();
    }

    void ProcessTouch(int id, Vector2 p, TouchPhase ph, bool playing, bool paused, bool learning)
    {
        bool ended = ph == TouchPhase.Ended || ph == TouchPhase.Canceled;

        // buton bul
        Btn hit = null;
        if (playing)
            foreach (var b in buttons) if (b.rect.Contains(p) || b.finger == id) { if (b.finger == id || b.finger == -1) { hit = b; break; } }
        if (paused && ph == TouchPhase.Began)
        {
            if (YesRect().Contains(p)) yesPressed = true;
            if (NoRect().Contains(p)) noPressed = true;
        }
        if (learning && MathActive && ph == TouchPhase.Began) MathTouch(p);

        if (hit != null)
        {
            if (ph == TouchPhase.Began) { hit.finger = id; if (hit.action == InputAction.Interact) InteractDown = true; }
            if (ended) hit.finger = -1;
            return;
        }
        if (!playing) { if (id == stickFinger) stickFinger = -1; if (id == lookFinger) lookFinger = -1; return; }

        // joystick (sol) / kamera (sag)
        if (ph == TouchPhase.Began)
        {
            if (p.x < Screen.width * 0.45f && stickFinger == -1 && p.y > Screen.height * 0.25f)
            { stickFinger = id; stickOrigin = stickPos = p; }
            else if (p.x >= Screen.width * 0.45f && lookFinger == -1)
            { lookFinger = id; lastLookPos = p; }
        }
        if (id == stickFinger)
        {
            if (ended) stickFinger = -1; else stickPos = p;
        }
        else if (id == lookFinger)
        {
            if (ended) lookFinger = -1;
            else { LookX += (p.x - lastLookPos.x) * 0.12f; lastLookPos = p; }
        }
    }

    void ApplyActions()
    {
        if (stickFinger != -1)
        {
            float max = 14f * u;
            Vector2 d = stickPos - stickOrigin;
            if (d.magnitude > max) { stickOrigin = stickPos - d.normalized * max; d = d.normalized * max; }
            Vector2 a = d / max;
            if (a.magnitude < 0.12f) a = Vector2.zero;
            MoveAxis = new Vector2(a.x, -a.y);
        }
        if (buttons != null)
            foreach (var b in buttons) if (b.action.HasValue && b.finger != -1) actions[(int)b.action.Value] = true;
        // sol joystick ileri tam yone yakinken otomatik kos istemiyoruz; sadece KOS tusu
    }

    Rect YesRect() { return new Rect(Screen.width / 2 - 22f * u, Screen.height / 2 + 2f * u, 20f * u, 14f * u); }
    Rect NoRect() { return new Rect(Screen.width / 2 + 2f * u, Screen.height / 2 + 2f * u, 20f * u, 14f * u); }

    // ---- Matematik oyunu icin sayi tuslari ----
    Rect NumRect(int i)
    {
        float s = 11f * u, gap = 1f * u;
        float x0 = Screen.width - (s * 3 + gap * 2) - 3f * u, y0 = Screen.height * 0.15f;
        int col = i % 3, row = i / 3;
        return new Rect(x0 + col * (s + gap), y0 + row * (s + gap), s, s);
    }
    static readonly string[] numLabels = { "1","2","3","4","5","6","7","8","9","-","0","SIL" };
    Rect EnterRect() { var r = NumRect(9); return new Rect(r.x, r.y + 12f * u, 3 * 11f * u + 2f * u, 11f * u); }

    void MathTouch(Vector2 p)
    {
        if (Math == null) return;
        for (int i = 0; i < 12; i++)
            if (NumRect(i).Contains(p))
            {
                string l = numLabels[i];
                if (l == "SIL") { if (Math.playerAnswer.text.Length > 0) Math.playerAnswer.text = Math.playerAnswer.text.Substring(0, Math.playerAnswer.text.Length - 1); }
                else Math.playerAnswer.text += l;
                return;
            }
        if (EnterRect().Contains(p)) submitPressed = true;
    }
    public static bool SubmitPressed { get { return Instance != null && Instance.submitPressed; } }
    static MobileInput Instance { get { return _inst; } }
    static MobileInput _inst;
    void OnEnable() { _inst = this; }

    // ---- Cizim ----
    void DrawBtn(Rect r, string text, bool down, int fs)
    {
        GUI.color = new Color(1, 1, 1, down ? 0.75f : 0.38f);
        GUI.DrawTexture(r, circle);
        GUI.color = new Color(1, 1, 1, 0.9f);
        GUI.DrawTexture(r, ring);
        var st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = fs, fontStyle = FontStyle.Bold, wordWrap = true };
        st.normal.textColor = Color.white;
        GUI.color = Color.white;
        GUI.Label(r, text, st);
    }

    void OnGUI()
    {
        if (buttons == null) return;
        bool inGame = player != null && Gc != null;
        if (!inGame) return;
        int fs = Mathf.RoundToInt(2.6f * u);
        if (Gc.IsPaused)
        {
            var bg = new Rect(Screen.width / 2 - 26f * u, Screen.height / 2 - 14f * u, 52f * u, 34f * u);
            GUI.color = new Color(0, 0, 0, 0.6f); GUI.DrawTexture(bg, square); GUI.color = Color.white;
            var st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = fs, fontStyle = FontStyle.Bold };
            st.normal.textColor = Color.white;
            GUI.Label(new Rect(bg.x, bg.y, bg.width, 14f * u), "Oyundan cikilsin mi?", st);
            DrawBtn(YesRect(), "EVET", false, fs);
            DrawBtn(NoRect(), "HAYIR", false, fs);
            return;
        }
        if (Gc.IsLearning)
        {
            if (MathActive)
            {
                for (int i = 0; i < 12; i++) DrawBtn(NumRect(i), numLabels[i], false, fs);
                DrawBtn(EnterRect(), "TAMAM", false, fs);
            }
            return;
        }
        // joystick
        float baseR = 14f * u;
        Vector2 c = stickFinger != -1 ? stickOrigin : new Vector2(18f * u, Screen.height - 20f * u);
        GUI.color = new Color(1, 1, 1, 0.25f);
        GUI.DrawTexture(new Rect(c.x - baseR, c.y - baseR, baseR * 2, baseR * 2), circle);
        GUI.color = new Color(1, 1, 1, 0.6f);
        GUI.DrawTexture(new Rect(c.x - baseR, c.y - baseR, baseR * 2, baseR * 2), ring);
        Vector2 k = stickFinger != -1 ? stickPos : c;
        float kr = 7f * u;
        GUI.color = new Color(1, 1, 1, stickFinger != -1 ? 0.8f : 0.45f);
        GUI.DrawTexture(new Rect(k.x - kr, k.y - kr, kr * 2, kr * 2), circle);
        GUI.color = Color.white;
        foreach (var b in buttons) DrawBtn(b.rect, b.label, b.finger != -1, b.label.Length > 2 ? Mathf.RoundToInt(2.1f * u) : fs);
    }
}
