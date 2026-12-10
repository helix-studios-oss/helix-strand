#nullable enable
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Strand.Unity.Editing
{
    /// <summary>Builds demo scenes: folders, materials, synthesized sounds, variables and Strand Events. Modules use it for their own demos.</summary>
    public sealed class DemoBuilder
    {
        public readonly string Folder;

        public DemoBuilder(string folder)
        {
            Folder = folder;
            StrandMenus.EnsureFolder(folder);
        }

        public string Sub(string name)
        {
            string path = Folder + "/" + name;
            StrandMenus.EnsureFolder(path);
            return path;
        }

        public static Scene NewScene() => EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        public void SaveScene(Scene scene, string path)
        {
            StrandMenus.EnsureFolder(path.Substring(0, path.LastIndexOf('/')));
            EditorSceneManager.SaveScene(scene, path);
        }

        public GameObject Primitive(PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material, Transform? parent = null, bool keepCollider = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!keepCollider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>A material made from the primitive's default one, so it matches Built-in, URP or HDRP.</summary>
        public Material Material(string name, Color color, float emission = 0f)
        {
            string path = $"{Sub("Materials")}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                material = new Material(probe.GetComponent<Renderer>().sharedMaterial);
                UnityEngine.Object.DestroyImmediate(probe);
                AssetDatabase.CreateAsset(material, path);
            }
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (emission > 0f && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        public AudioClip? Sound(string name, float[] samples) => DemoAudio.Create($"{Sub("Audio")}/{name}.wav", samples);

        /// <summary>The demo's Global Variables, in a Resources folder so they apply when Play starts.</summary>
        public StrandGlobalVariables Globals(string name, params StrandVariable[] variables)
        {
            string path = $"{Sub("Resources")}/{name}.asset";
            var globals = AssetDatabase.LoadAssetAtPath<StrandGlobalVariables>(path);
            if (globals == null)
            {
                globals = ScriptableObject.CreateInstance<StrandGlobalVariables>();
                AssetDatabase.CreateAsset(globals, path);
            }
            globals.Variables.Clear();
            globals.Variables.AddRange(variables);
            EditorUtility.SetDirty(globals);
            return globals;
        }

        public static StrandLocalVariables Locals(GameObject go, params StrandVariable[] variables)
        {
            var locals = go.GetComponent<StrandLocalVariables>() ?? go.AddComponent<StrandLocalVariables>();
            locals.Variables.Clear();
            locals.Variables.AddRange(variables);
            return locals;
        }

        public static StrandVariable Number(string name, double value = 0) => new StrandVariable { name = name, type = StrandVariableType.Number, number = value };
        public static StrandVariable Text(string name, string value = "") => new StrandVariable { name = name, type = StrandVariableType.Text, text = value };
        public static StrandVariable Bool(string name, bool value = false) => new StrandVariable { name = name, type = StrandVariableType.Bool, flag = value };

        public static StrandEvent AddEvent(GameObject go, string document, params UnityEngine.Object?[] references)
        {
            var ev = go.AddComponent<StrandEvent>();
            var so = new SerializedObject(ev);
            so.FindProperty("document").stringValue = document;
            var refs = so.FindProperty("references");
            refs.arraySize = references.Length;
            for (int i = 0; i < references.Length; i++) refs.GetArrayElementAtIndex(i).objectReferenceValue = references[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return ev;
        }

        /// <summary>Adds a Save State (Save module) by type name, so demos work without the module.</summary>
        public static void AddSaveState(GameObject go, string id, bool active, bool transform = true)
        {
            var type = Type.GetType("Strand.Modules.Save.StrandSaveState, HelixStudios.Strand.Save");
            if (type == null) return;
            var component = go.AddComponent(type);
            var so = new SerializedObject(component);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("activeState").boolValue = active;
            so.FindProperty("transformState").boolValue = transform;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Saves a scene object as a prefab in the demo's Prefabs folder and removes it from the scene.</summary>
        public GameObject Prefab(GameObject go)
        {
            string path = $"{Sub("Prefabs")}/{go.name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }
    }
}
