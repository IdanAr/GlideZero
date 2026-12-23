using System;
using System.IO;
using Hoverboard.Game.Boot;
using Hoverboard.Game.UI;
using Hoverboard.Game.Views;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Hoverboard.Editor
{
    /// <summary>
    /// Makes the Boot scene and whatever a player build needs for it. Running it again
    /// changes nothing.
    /// </summary>
    public static class ProjectSetup
    {
        const string ScenePath = "Assets/Scenes/Boot.unity";
        const string KeepFolder = "Assets/Hoverboard/Resources/ShaderKeep";
        const string LitShader = "Universal Render Pipeline/Lit";
        const string UnlitShader = "Universal Render Pipeline/Unlit";
        const string TextShader = "UI/Default";

        [MenuItem("Hoverboard/Create Boot Scene")]
        public static void CreateBootScene()
        {
            // The game makes its materials in code with Shader.Find, so a build sees no
            // use of these shaders and would strip them.
            IncludeShaders(LitShader, UnlitShader, TextShader, ViewMaterials.ToonShader,
                ViewMaterials.WaterShader, ViewMaterials.SkyShader, ViewMaterials.BurstShader, ViewMaterials.BubbleShader);

            // Materials in Resources keep the variants those materials are made with.
            Directory.CreateDirectory(KeepFolder);
            AssetDatabase.Refresh();
            var glow = KeepMaterial("LitEmissive", LitShader);
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", Color.white * 4f);
            glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            EditorUtility.SetDirty(glow);
            KeepMaterial("Lit", LitShader);
            KeepToon("Toon", 0f, 0f);
            KeepToon("ToonEmissive", 1.5f, 0f);
            KeepToon("ToonOutlined", 0f, 2f);
            // The scenery is drawn many at once.
            KeepToon("ToonInstanced", 0f, 1f, instanced: true);
            KeepToon("ToonInstancedEmissive", 1.5f, 1f, instanced: true);
            KeepMaterial("Unlit", UnlitShader);
            var translucent = KeepMaterial("UnlitTranslucent", UnlitShader);
            ViewMaterials.MakeTranslucent(translucent);
            EditorUtility.SetDirty(translucent);

            KeepNightBloom();
            KeepScreenPanel();

            CreateScene();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        static void CreateScene()
        {
            if (File.Exists(ScenePath))
            {
                // Saving it again would only give its objects new ids.
                var roots = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single).GetRootGameObjects();
                if (roots.Length == 1 && roots[0].GetComponent<GameBootstrap>() != null) return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException($"Could not save {ScenePath}.");
        }

        static Material KeepMaterial(string name, string shaderName)
        {
            var path = $"{KeepFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            material = new Material(FindShader(shaderName));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void KeepToon(string name, float emission, float outlinePixels, bool instanced = false)
        {
            var path = $"{KeepFolder}/{name}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            var material = ViewMaterials.Toon(name, Color.white, emission, outlinePixels);
            material.enableInstancing = instanced;
            AssetDatabase.CreateAsset(material, path);
        }

        /// <summary>
        /// Saved rather than made in code, so that a build keeps the shaders that draw it.
        /// The layout grows on a wider or taller screen and never shrinks below 1920x1080.
        /// </summary>
        static void KeepScreenPanel()
        {
            const string path = "Assets/Hoverboard/Resources/" + ScreenHost.PanelResource + ".asset";
            const string themePath = "Assets/Hoverboard/Game/UI/Screens/Theme.tss";
            if (AssetDatabase.LoadAssetAtPath<PanelSettings>(path) != null) return;
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(themePath);
            if (panel.themeStyleSheet == null) throw new InvalidOperationException($"{themePath} is missing.");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.Expand;
            AssetDatabase.CreateAsset(panel, path);
        }

        static void KeepNightBloom()
        {
            var path = $"{KeepFolder}/NightBloom.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null) return;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>();
            bloom.name = nameof(Bloom);
            WorldLook.SetBloom(bloom, WorldLook.NightBloom);
            AssetDatabase.AddObjectToAsset(bloom, profile);
            EditorUtility.SetDirty(profile);
        }

        static void IncludeShaders(params string[] shaderNames)
        {
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0];
            var serialized = new SerializedObject(settings);
            var included = serialized.FindProperty("m_AlwaysIncludedShaders");
            foreach (var name in shaderNames)
            {
                var shader = FindShader(name);
                var present = false;
                for (var i = 0; i < included.arraySize && !present; i++)
                    present = included.GetArrayElementAtIndex(i).objectReferenceValue == shader;
                if (present) continue;

                included.arraySize++;
                included.GetArrayElementAtIndex(included.arraySize - 1).objectReferenceValue = shader;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static Shader FindShader(string name)
        {
            var shader = Shader.Find(name);
            if (shader == null) throw new InvalidOperationException($"Shader '{name}' is missing.");
            return shader;
        }
    }
}
