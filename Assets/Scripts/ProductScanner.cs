using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using Image = UnityEngine.UI.Image;
using Vuforia;

/// <summary>
/// Creates one Vuforia Image Target per product photo at runtime and shows an
/// info panel on screen when the camera recognizes the object.
/// Edit names / texts / colors in the Inspector (ProductScanner object).
/// </summary>
public class ProductScanner : MonoBehaviour
{
    [System.Serializable]
    public class Product
    {
        public string name = "Product";
        [Tooltip("One or more photos of the object (each becomes an Image Target).")]
        public Texture2D[] images;
        [Tooltip("Real width of the photographed surface, in meters.")]
        public float widthMeters = 0.1f;
        [TextArea(4, 12)] public string info = "";
        public Color color = new Color(0.1f, 0.4f, 0.8f, 0.92f);
        [Tooltip("Number used in the capture file names (captured_<id>_...).")]
        public int captureId = -1;
    }

    public Product[] products;
    [Tooltip("Also use the phone photos in Assets/Targets (usually worse than webcam captures).")]
    public bool usePhonePhotos = false;
    [Tooltip("Show the yellow frame and the capture help text.")]
    public bool showCaptureUI = false;

    [TextArea] public string idleMessage = "Montrez la carte que vous voulez connaitre...";

    // UI
    GameObject panel;
    Image panelBg;
    Text titleText;
    Text infoText;
    Text idleText;

    // tracking state: which products are currently visible
    readonly Dictionary<ObserverBehaviour, Product> targetToProduct = new Dictionary<ObserverBehaviour, Product>();
    readonly HashSet<ObserverBehaviour> tracked = new HashSet<ObserverBehaviour>();

    void Start()
    {
        BuildUI();
        ShowNone();
        if (VuforiaApplication.Instance.IsRunning) CreateTargets();
        else VuforiaApplication.Instance.OnVuforiaStarted += CreateTargets;
    }

    void OnDestroy()
    {
        if (VuforiaApplication.Instance != null)
            VuforiaApplication.Instance.OnVuforiaStarted -= CreateTargets;
    }

    void CreateTargets()
    {
        VuforiaApplication.Instance.OnVuforiaStarted -= CreateTargets;
        vuforiaReady = true;
        try { VuforiaBehaviour.Instance.CameraDevice.SetFrameFormat(Vuforia.PixelFormat.RGB888, true); }
        catch (System.Exception e) { Debug.LogWarning("[ProductScanner] SetFrameFormat: " + e.Message); }
        for (int pi = 0; pi < products.Length; pi++)
        {
            var p = products[pi];
            if (usePhonePhotos && p.images != null)
                for (int i = 0; i < p.images.Length; i++)
                    if (p.images[i] != null) AddTarget(p, ToRGB24(p.images[i]), p.name + "_photo" + i);

            // targets captured earlier with the webcam (keys 1/2/3)
            if (Directory.Exists(CaptureFolder))
                foreach (var f in Directory.GetFiles(CaptureFolder, "captured_" + CapId(pi) + "_*.png"))
                {
                    var t = new Texture2D(2, 2, TextureFormat.RGB24, false);
                    t.LoadImage(File.ReadAllBytes(f));
                    AddTarget(p, ToRGB24(t), p.name + "_" + Path.GetFileNameWithoutExtension(f));
                }
        }
    }

    int CapId(int i) { return products[i].captureId >= 0 ? products[i].captureId : i; }

    ObserverBehaviour AddTarget(Product p, Texture2D tex, string targetName)
    {
        if (tex == null) return null;
        var target = VuforiaBehaviour.Instance.ObserverFactory.CreateImageTarget(tex, p.widthMeters, targetName);
        if (target == null) { Debug.LogWarning("[ProductScanner] Could not create target " + targetName); return null; }
        targetToProduct[target] = p;
        target.OnTargetStatusChanged += OnStatusChanged;
        AddMarker(target, p);
        Debug.Log("[ProductScanner] Target ready: " + targetName);
        return target;
    }

    // ---------- Capture a target from the live webcam image ----------
    string CaptureFolder { get { return Path.Combine(Application.dataPath, "Targets/Cards"); } }
    bool vuforiaReady;
    readonly List<KeyValuePair<ObserverBehaviour, string>> captureHistory = new List<KeyValuePair<ObserverBehaviour, string>>();
    bool capturing;
    GameObject frameGO;
    Text helpText;
    float flashUntil;
    string flashMsg;

    void Update()
    {
        if (!vuforiaReady || capturing) return;
        for (int i = 0; i < products.Length && i < 9; i++)
            if (KeyDown(i + 1)) { StartCoroutine(Capture(i)); break; }
        if (KeyDown(0)) UndoLastCapture();
        if (helpText != null)
        {
            helpText.gameObject.SetActive(showCaptureUI);
            frameGO.SetActive(showCaptureUI);
            helpText.text = Time.time < flashUntil ? flashMsg : CaptureHelp();
        }
    }

    string CaptureHelp()
    {
        string s = "Carte dans le cadre, puis : ";
        for (int i = 0; i < products.Length; i++) s += "[" + (i + 1) + "] " + products[i].name.Split('-')[0].Trim() + "   ";
        return s + "[Retour] annuler";
    }

    static bool KeyDown(int n)
    {
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return false;
        switch (n)
        {
            case 0: return kb.backspaceKey.wasPressedThisFrame || kb.digit0Key.wasPressedThisFrame;
            case 1: return kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame;
            case 2: return kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame;
            case 3: return kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame;
            case 4: return kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame;
            case 5: return kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame;
        }
        return false;
#else
        if (n == 0) return Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.Alpha0);
        return Input.GetKeyDown(KeyCode.Alpha0 + n) || Input.GetKeyDown(KeyCode.Keypad0 + n);
#endif
    }

    IEnumerator Capture(int productIndex)
    {
        capturing = true;
        yield return null;
        Texture2D crop = null;
        try { crop = GrabCameraFrame(); }
        catch (System.Exception e) { Debug.LogWarning("[ProductScanner] Camera frame grab failed: " + e.Message); }

        if (crop == null)
        {
            flashMsg = "Impossible de lire l'image camera, reessayez";
            flashUntil = Time.time + 3f;
            capturing = false;
            yield break;
        }

        var p = products[productIndex];
        string stamp = System.DateTime.Now.ToString("HHmmss");
        var newTarget = AddTarget(p, crop, p.name + "_cam" + stamp);
        string file = Path.Combine(CaptureFolder, "captured_" + CapId(productIndex) + "_" + stamp + ".png");
        if (newTarget != null) captureHistory.Add(new KeyValuePair<ObserverBehaviour, string>(newTarget, file));
        try
        {
            Directory.CreateDirectory(CaptureFolder);
            File.WriteAllBytes(file, crop.EncodeToPNG());
            Debug.Log("[ProductScanner] Captured target for " + p.name + " -> " + file);
        }
        catch (System.Exception e) { Debug.LogWarning("[ProductScanner] Could not save capture: " + e.Message); }

        flashMsg = "Photo enregistree pour : " + p.name + "  -  retirez l'objet puis remontrez-le";
        flashUntil = Time.time + 3f;
        capturing = false;
    }

    // Reads the current webcam frame from Vuforia and crops the yellow frame area.
    Texture2D GrabCameraFrame()
    {
        var img = VuforiaBehaviour.Instance.CameraDevice.GetCameraImage(Vuforia.PixelFormat.RGB888);
        if (img == null || img.Pixels == null || img.Width <= 0) return null;
        int W = img.Width, H = img.Height, stride = img.Stride > 0 ? img.Stride : W * 3;
        byte[] px = img.Pixels;

        int cw = Mathf.RoundToInt(W * FrameW), ch = Mathf.RoundToInt(H * FrameH);
        int x0 = (W - cw) / 2, y0 = (H - ch) / 2;
        // keep targets small: max 640 px wide
        int step = Mathf.Max(1, Mathf.CeilToInt(cw / 640f));
        int ow = cw / step, oh = ch / step;
        var cols = new Color32[ow * oh];
        for (int oy = 0; oy < oh; oy++)
        {
            int srcY = y0 + oy * step;                 // image rows are top-down
            int dstRow = (oh - 1 - oy) * ow;           // texture rows are bottom-up
            for (int ox = 0; ox < ow; ox++)
            {
                int i = srcY * stride + (x0 + ox * step) * 3;
                cols[dstRow + ox] = new Color32(px[i], px[i + 1], px[i + 2], 255);
            }
        }
        var tex = new Texture2D(ow, oh, TextureFormat.RGB24, false);
        tex.SetPixels32(cols);
        tex.Apply();
        if (ow < 480)
        {
            int nw = 480, nh = Mathf.RoundToInt(oh * 480f / ow);
            var big = new Texture2D(nw, nh, TextureFormat.RGB24, false);
            var bc = new Color[nw * nh];
            for (int y = 0; y < nh; y++)
                for (int x = 0; x < nw; x++)
                    bc[y * nw + x] = tex.GetPixelBilinear((x + 0.5f) / nw, (y + 0.5f) / nh);
            big.SetPixels(bc);
            big.Apply();
            Destroy(tex);
            return big;
        }
        return tex;
    }

    public void CaptureFromEditor(int productIndex) { if (vuforiaReady && !capturing && productIndex < products.Length) StartCoroutine(Capture(productIndex)); }
    public void UndoFromEditor() { UndoLastCapture(); }

    void UndoLastCapture()
    {
        if (captureHistory.Count == 0) { flashMsg = "Rien a annuler"; flashUntil = Time.time + 2f; return; }
        var last = captureHistory[captureHistory.Count - 1];
        captureHistory.RemoveAt(captureHistory.Count - 1);
        string pname = targetToProduct.ContainsKey(last.Key) ? targetToProduct[last.Key].name : "";
        tracked.Remove(last.Key);
        targetToProduct.Remove(last.Key);
        if (last.Key != null) Destroy(last.Key.gameObject);
        try { if (File.Exists(last.Value)) File.Delete(last.Value); } catch { }
        Refresh();
        flashMsg = "Derniere photo annulee (" + pname + ")";
        flashUntil = Time.time + 2.5f;
    }

    static void SetMarkers(ObserverBehaviour t, bool on)
    {
        var m = t.transform.Find("Marker");
        if (m != null) m.gameObject.SetActive(on);
    }

    const float FrameW = 0.45f, FrameH = 0.8f;

    // Vuforia wants an uncompressed RGB24/RGBA32 readable texture.
    static Texture2D ToRGB24(Texture2D src)
    {
        if (!src.isReadable)
        {
            Debug.LogError("[ProductScanner] Texture " + src.name + " is not readable (enable Read/Write in import settings).");
            return null;
        }
        var t = new Texture2D(src.width, src.height, TextureFormat.RGB24, false);
        t.SetPixels(src.GetPixels());
        t.Apply();
        t.name = src.name;
        return t;
    }

    // Small 3D marker floating above the object, so you see where it was detected.
    void AddMarker(ObserverBehaviour target, Product p)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(cube.GetComponent<Collider>());
        cube.name = "Marker";
        cube.transform.SetParent(target.transform, false);
        float s = p.widthMeters * 0.15f;
        cube.transform.localScale = new Vector3(s, s, s);
        cube.transform.localPosition = new Vector3(0, s, 0);
        var r = cube.GetComponent<Renderer>();
        var c = p.color; c.a = 1f;
        r.material.color = c;
        cube.AddComponent<Spin>();
    }

    void OnStatusChanged(ObserverBehaviour behaviour, TargetStatus status)
    {
        bool visible = status.Status == Status.TRACKED;
        if (visible) tracked.Add(behaviour); else tracked.Remove(behaviour);
        SetMarkers(behaviour, visible);   // hide the cube when the object is not really seen
        Refresh();
    }

    void Refresh()
    {
        Product shown = null;
        foreach (var b in tracked) { shown = targetToProduct[b]; break; }
        if (shown == null) ShowNone(); else Show(shown);
    }

    void Show(Product p)
    {
        panel.SetActive(true);
        idleText.gameObject.SetActive(false);
        panelBg.color = p.color;
        titleText.text = p.name;
        infoText.text = p.info;
    }

    void ShowNone()
    {
        panel.SetActive(false);
        idleText.gameObject.SetActive(true);
        idleText.text = idleMessage;
    }

    // ---------- UI built in code (no prefab needed) ----------
    void BuildUI()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var canvasGO = new GameObject("InfoCanvas");
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        canvasGO.AddComponent<GraphicRaycaster>();

        // info box (right side)
        panel = new GameObject("InfoPanel");
        panel.transform.SetParent(canvasGO.transform, false);
        panelBg = panel.AddComponent<Image>();
        var prt = panel.GetComponent<RectTransform>();
        prt.anchorMin = new Vector2(1, 0.5f);
        prt.anchorMax = new Vector2(1, 0.5f);
        prt.pivot = new Vector2(1, 0.5f);
        prt.anchoredPosition = new Vector2(-30, 0);
        prt.sizeDelta = new Vector2(430, 520);

        titleText = MakeText(panel.transform, font, 34, FontStyle.Bold, TextAnchor.UpperLeft);
        var trt = titleText.rectTransform;
        trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(1, 1);
        trt.pivot = new Vector2(0.5f, 1);
        trt.offsetMin = new Vector2(24, -80); trt.offsetMax = new Vector2(-24, -20);

        infoText = MakeText(panel.transform, font, 22, FontStyle.Normal, TextAnchor.UpperLeft);
        var irt = infoText.rectTransform;
        irt.anchorMin = new Vector2(0, 0); irt.anchorMax = new Vector2(1, 1);
        irt.offsetMin = new Vector2(24, 20); irt.offsetMax = new Vector2(-24, -90);

        // hint at the bottom when nothing is detected
        idleText = MakeText(canvasGO.transform, font, 26, FontStyle.Bold, TextAnchor.MiddleCenter);
        var hrt = idleText.rectTransform;
        hrt.anchorMin = new Vector2(0, 0); hrt.anchorMax = new Vector2(1, 0);
        hrt.pivot = new Vector2(0.5f, 0);
        hrt.anchoredPosition = new Vector2(0, 30);
        hrt.sizeDelta = new Vector2(-60, 60);
        var outline = idleText.gameObject.AddComponent<Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(2, -2);

        // capture frame (center rectangle)
        frameGO = new GameObject("CaptureFrame");
        frameGO.transform.SetParent(canvasGO.transform, false);
        var frt = frameGO.AddComponent<RectTransform>();
        frt.anchorMin = new Vector2(0.5f - FrameW / 2, 0.5f - FrameH / 2);
        frt.anchorMax = new Vector2(0.5f + FrameW / 2, 0.5f + FrameH / 2);
        frt.offsetMin = frt.offsetMax = Vector2.zero;
        MakeBar(frameGO.transform, new Vector2(0, 1), new Vector2(1, 1));
        MakeBar(frameGO.transform, new Vector2(0, 0), new Vector2(1, 0));
        MakeBar(frameGO.transform, new Vector2(0, 0), new Vector2(0, 1));
        MakeBar(frameGO.transform, new Vector2(1, 0), new Vector2(1, 1));
        frameGO.transform.SetAsFirstSibling();

        helpText = MakeText(canvasGO.transform, font, 20, FontStyle.Bold, TextAnchor.MiddleCenter);
        var hlp = helpText.rectTransform;
        hlp.anchorMin = new Vector2(0, 1); hlp.anchorMax = new Vector2(1, 1);
        hlp.pivot = new Vector2(0.5f, 1);
        hlp.anchoredPosition = new Vector2(0, -10);
        hlp.sizeDelta = new Vector2(-40, 40);
        helpText.color = Color.yellow;
        var o2 = helpText.gameObject.AddComponent<Outline>();
        o2.effectColor = Color.black;
        frameGO.SetActive(showCaptureUI);
        helpText.gameObject.SetActive(showCaptureUI);
    }

    static void MakeBar(Transform parent, Vector2 aMin, Vector2 aMax)
    {
        var go = new GameObject("Bar");
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = new Color(1f, 1f, 0f, 0.8f);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.sizeDelta = new Vector2(4, 4);
        rt.anchoredPosition = Vector2.zero;
    }

    static Text MakeText(Transform parent, Font font, int size, FontStyle style, TextAnchor anchor)
    {
        var go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = anchor;
        t.color = Color.white;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }
}

public class Spin : MonoBehaviour
{
    void Update() { transform.Rotate(0, 90f * Time.deltaTime, 0, Space.Self); }
}
