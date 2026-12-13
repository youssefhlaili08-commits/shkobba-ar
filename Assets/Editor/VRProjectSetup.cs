using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Vuforia;

// Makes every image in Assets/Targets readable + uncompressed (required by Vuforia).
public class TargetTextureImporter : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').StartsWith("Assets/Targets/")) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Default;
        ti.isReadable = true;
        ti.mipmapEnabled = false;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.maxTextureSize = 1024;
    }
}

public static class VRProjectSetup
{
    const string LicenseFile = "Assets/Editor/VuforiaLicense.txt";

    [MenuItem("VR Project/1 - Apply Vuforia License")]
    public static void ApplyLicense()
    {
        if (!File.Exists(LicenseFile)) { Debug.LogWarning("[VR Project] No " + LicenseFile + " found."); return; }
        string key = File.ReadAllText(LicenseFile).Trim();
        if (string.IsNullOrEmpty(key)) { Debug.LogWarning("[VR Project] License file is empty."); return; }
        VuforiaConfiguration.Instance.Vuforia.LicenseKey = key;
        EditorUtility.SetDirty(VuforiaConfiguration.Instance);
        AssetDatabase.SaveAssets();
        Debug.Log("[VR Project] Vuforia license key applied (" + key.Length + " chars).");
    }

    [MenuItem("VR Project/2 - Setup AR Scene")]
    public static void SetupScene()
    {
        if (Application.isPlaying) { Debug.LogWarning("[VR Project] Stop Play mode before running Setup."); return; }
        AssetDatabase.Refresh();
        ApplyLicense();

        // 1) AR Camera instead of Main Camera
        if (Object.FindFirstObjectByType<VuforiaBehaviour>() == null)
        {
            var main = GameObject.Find("Main Camera");
            if (main != null) Object.DestroyImmediate(main);

            bool ok = EditorApplication.ExecuteMenuItem("GameObject/Vuforia Engine/AR Camera");
            if (!ok || Object.FindFirstObjectByType<VuforiaBehaviour>() == null)
            {
                var cam = new GameObject("ARCamera");
                cam.tag = "MainCamera";
                cam.AddComponent<Camera>();
                cam.AddComponent<VuforiaBehaviour>();
                Debug.Log("[VR Project] AR Camera created manually.");
            }
        }

        // 2) Scanner object with the 3 products
        var existing = Object.FindFirstObjectByType<ProductScanner>();
        if (existing != null) Object.DestroyImmediate(existing.gameObject);
        var go = new GameObject("ProductScanner");
        var s = go.AddComponent<ProductScanner>();
        s.products = new[]
        {
            new ProductScanner.Product {
                name = "Dame de Carreau - Moujira Dinari",
                images = new Texture2D[0],
                widthMeters = 0.06f,
                captureId = 1,
                color = new Color(0.92f, 0.45f, 0.05f, 0.92f),
                info =
                    "Valeur : 9\n" +
                    "Carte de carreau : compte pour Dinari.\n" +
                    "Ramasse une Dame ou des cartes dont la somme fait 9.\n" +
                    "\n\nPoints Chkobba : Karta (plus de cartes), Dinari (plus de carreaux), Haya (7 carreau), Barmila (plus de 7), chaque Chkobba."
            },
            new ProductScanner.Product {
                name = "Valet de Carreau - Kawal Dinari",
                images = new Texture2D[0],
                widthMeters = 0.06f,
                captureId = 2,
                color = new Color(0.1f, 0.55f, 0.3f, 0.92f),
                info =
                    "Valeur : 8\n" +
                    "Carte de carreau : compte pour Dinari.\n" +
                    "Ramasse un Valet ou des cartes dont la somme fait 8.\n" +
                    "\n\nPoints Chkobba : Karta (plus de cartes), Dinari (plus de carreaux), Haya (7 carreau), Barmila (plus de 7), chaque Chkobba."
            },
            new ProductScanner.Product {
                name = "Roi de Carreau - King Dinari",
                images = new Texture2D[0],
                widthMeters = 0.06f,
                captureId = 3,
                color = new Color(0.1f, 0.2f, 0.55f, 0.92f),
                info =
                    "Valeur : 10\n" +
                    "La carte la plus forte (el Rey).\n" +
                    "Carte de carreau : compte pour Dinari.\n" +
                    "Ramasse un Roi ou des cartes dont la somme fait 10.\n" +
                    "\n\nPoints Chkobba : Karta (plus de cartes), Dinari (plus de carreaux), Haya (7 carreau), Barmila (plus de 7), chaque Chkobba."
            },
        };

        EditorSceneManager.MarkSceneDirty(go.scene);
        EditorSceneManager.SaveOpenScenes();
        Selection.activeGameObject = go;
        Debug.Log("[VR Project] AR scene ready. Press Play and show an object to the webcam.");
    }

    [MenuItem("VR Project/Capture (Play mode)/1 - Moujira (Dame)")] static void Cap0() { Cap(0); }
    [MenuItem("VR Project/Capture (Play mode)/2 - Kawal (Valet)")] static void Cap1() { Cap(1); }
    [MenuItem("VR Project/Capture (Play mode)/3 - King (Roi)")] static void Cap2() { Cap(2); }
    [MenuItem("VR Project/Capture (Play mode)/Annuler la derniere")] static void CapUndo()
    {
        var s = Object.FindFirstObjectByType<ProductScanner>();
        if (s != null && Application.isPlaying) s.UndoFromEditor();
    }
    static void Cap(int i)
    {
        var s = Object.FindFirstObjectByType<ProductScanner>();
        if (s == null || !Application.isPlaying) { Debug.LogWarning("[VR Project] Press Play first."); return; }
        s.CaptureFromEditor(i);
    }

    static Texture2D Load(string file)
    {
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Targets/" + file + ".jpg");
        if (t == null) Debug.LogError("[VR Project] Missing Assets/Targets/" + file + ".jpg");
        return t;
    }
}
