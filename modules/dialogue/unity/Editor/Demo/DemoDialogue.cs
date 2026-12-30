#nullable enable
using System.IO;
using Strand.Modules.Camera;
using Strand.Modules.Character;
using Strand.Modules.Character.Demo;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Dialogue.Demo
{
    /// <summary>
    /// Dialogue with Character and Camera on the studio platform. Mira, an actor with portraits for her
    /// expressions, talks in a menu that loops: options once, greyed until earned, random news, gestures, a camera
    /// shot of her own and one for a line, and a tour of the four box styles. Rook asks for a password with a timer
    /// and shuffled answers. A sign narrates; Pip and Tess chat in bubbles while the game goes on; pads switch the
    /// style. H shows the history. No sounds. Events: Editor/Demo/Data/dialogue.json.
    /// </summary>
    [InitializeOnLoad]
    static class DemoDialogue
    {
        const string Id = "dialogue";
        const string Folder = DemoLayout.Root + "/Dialogue";
        const string Scene = Folder + "/Dialogue.unity";
        const string Data = "Packages/com.helixstudios.strand.dialogue/Editor/Demo/Data/dialogue.json";
        // The same binding as the Events in Data/dialogue.json.
        const string Talk = "<Keyboard>/e|<Gamepad>/buttonWest";
        const float Radius = 13f;

        static DemoDialogue() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Dialogue", false, 30)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Icon = "messages-square",
                TitleEn = "Module: Dialogue",
                TitleEs = "Módulo: Dialogue",
                SummaryEn = "Conversations with Character and Camera: Mira, an actor with expression portraits, answers from a menu that loops (options once, greyed until earned, random news, gestures, her own camera shot) and tours the four box styles. Rook asks for a password with a timer and shuffled answers. A sign narrates, Pip and Tess chat in bubbles while you walk, pads switch the style and H shows the history. No sounds.",
                SummaryEs = "Conversaciones con Character y Camera: Mira, un actor con retratos por expresión, responde desde un menú que se repite (opciones de una vez, grises hasta ganarlas, noticias al azar, gestos, su propia cámara) y muestra los cuatro estilos de caja. Rook pide una contraseña con tiempo y respuestas mezcladas. Un cartel narra, Pip y Tess charlan en globos mientras caminás, unas placas cambian el estilo y H muestra el historial. Sin sonido.",
                ControlsEn = "**WASD** moves · **E** talks to whoever is near · **Space** or a click goes on · **1-9** or the arrows pick an answer · **H** shows the history",
                ControlsEs = "**WASD** mueve · **E** habla con quien esté cerca · **Espacio** o un clic sigue · **1-9** o las flechas eligen respuesta · **H** muestra el historial",
                ScenePath = Scene,
                Select = "Player",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                DialogueIds.Say, DialogueIds.Choice, DialogueIds.Option, DialogueIds.RandomLine, DialogueIds.Bubble,
                DialogueIds.Visited, DialogueIds.SetStyle, DialogueIds.Narrate, DialogueIds.OnStart, DialogueIds.OnEnd,
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            DemoCharacter.Studio(b, Folder, Radius);
            var world = new GameObject("Grounds").transform;
            var shots = new GameObject("Shots").transform;
            var prefab = DemoCast.Prefab();
            b.Globals("Dialogue", DemoBuilder.Number("mira_visits"));

            // ---- the player
            var player = DemoCharacter.Character(b, "Player", new Vector3(0, 0, -5f), new Color(0.655f, 0.545f, 0.98f), prefab);
            player.tag = "Player";
            var character = player.GetComponent<StrandCharacter>();
            character.Footsteps.enabled = false;
            DemoCharacter.Keep(character);
            var you = player.AddComponent<StrandSpeaker>();
            you.DisplayName = "You";
            you.Color = new Color(0.655f, 0.545f, 0.98f);

            // ---- Mira: an actor asset with a portrait for each expression, at her desk
            var mira = Asset<StrandDialogueActor>(b, "Mira");
            mira.DisplayName = "Mira";
            mira.Description = "Keeper of the archive. Knows every word ever said on the platform.";
            mira.Color = new Color(0.96f, 0.62f, 0.22f);
            var hair = new Color(0.55f, 0.2f, 0.12f);
            var backdrop = new Color(0.98f, 0.82f, 0.55f);
            mira.Portrait = Portrait(b, "Mira", hair, backdrop, "neutral", glasses: true);
            mira.Expressions.Clear();
            foreach (var mood in new[] { "happy", "surprised", "thinking", "worried" })
                mira.Expressions.Add(new StrandDialogueActor.Expression { id = mood, portrait = Portrait(b, "Mira", hair, backdrop, mood, glasses: true) });
            EditorUtility.SetDirty(mira);
            var miraGo = Npc(b, prefab, "Mira", new Vector3(-4.5f, 0, 3.5f), mira.Color);
            DemoCast.Dress(miraGo, "Merchant");
            var miraSpeaker = miraGo.AddComponent<StrandSpeaker>();
            miraSpeaker.Actor = mira;
            miraSpeaker.GestureLayer = "Upper Body";
            miraSpeaker.Shot = CloseUp(shots, "Mira Shot", miraGo.transform, new Vector3(2.3f, 1.7f, 1.3f));
            Prop(b, world, "Desk", new Vector3(-6.2f, 0.45f, 4.6f), new Vector3(2.4f, 0.9f, 1f), new Color(0.45f, 0.3f, 0.18f));
            Prop(b, world, "Shelf", new Vector3(-6.8f, 1.3f, 6.6f), new Vector3(3.2f, 2.6f, 0.6f), new Color(0.38f, 0.25f, 0.15f));
            for (int i = 0; i < 6; i++)
                Prop(b, world, "Book " + (i + 1), new Vector3(-8f + i * 0.45f, 1.9f - (i % 2) * 0.9f, 6.2f), new Vector3(0.3f, 0.6f, 0.4f),
                    Color.HSVToRGB(i / 6f, 0.55f, 0.8f));

            // ---- Rook: a Speaker without an actor (its own name, color and portrait), at the gate
            var rook = Npc(b, prefab, "Rook", new Vector3(4.5f, 0, 4.5f), new Color(0.45f, 0.6f, 0.85f));
            DemoCast.Dress(rook, "Companion");
            var rookSpeaker = rook.AddComponent<StrandSpeaker>();
            rookSpeaker.DisplayName = "Rook";
            rookSpeaker.Color = new Color(0.45f, 0.65f, 0.95f);
            rookSpeaker.Portrait = Portrait(b, "Rook", new Color(0.25f, 0.27f, 0.32f), new Color(0.62f, 0.74f, 0.9f), "stern", glasses: false);
            rookSpeaker.GestureLayer = "Upper Body";
            rookSpeaker.Shot = CloseUp(shots, "Rook Shot", rook.transform, new Vector3(-2.3f, 1.7f, 1.3f));
            DemoBuilder.Locals(rook, DemoBuilder.Bool("in_reach"), DemoBuilder.Bool("answered"));
            var stone = new Color(0.52f, 0.5f, 0.55f);
            Prop(b, world, "Gate Left", new Vector3(3.3f, 1.4f, 7.5f), new Vector3(0.6f, 2.8f, 0.6f), stone);
            Prop(b, world, "Gate Right", new Vector3(6.7f, 1.4f, 7.5f), new Vector3(0.6f, 2.8f, 0.6f), stone);
            Prop(b, world, "Gate Bar", new Vector3(5f, 1.1f, 7.5f), new Vector3(2.8f, 0.25f, 0.25f), new Color(0.85f, 0.25f, 0.2f));
            var gateShot = Shot<ShotTypeFixed>(shots, "Gate Shot", 38);
            gateShot.Type.lookAt.target.Target = GameObject.Find("Gate Bar").transform;
            gateShot.Type.lookAt.height = 0.3f;
            gateShot.Shot.transform.position = new Vector3(0.5f, 3f, 1.5f);
            gateShot.Shot.transform.rotation = Quaternion.LookRotation(new Vector3(5f, 1.4f, 7.5f) - gateShot.Shot.transform.position);

            // ---- the sign, and Pip and Tess by the fountain
            var sign = Prop(b, world, "Archive Sign", new Vector3(-7.5f, 0.9f, -1.5f), new Vector3(1.6f, 1f, 0.2f), new Color(0.6f, 0.45f, 0.28f));
            sign.GetComponent<Collider>().isTrigger = false;
            Reach(sign, new Vector3(0, -0.4f, 0), 2.4f / 1.6f);
            DemoBuilder.Locals(sign, DemoBuilder.Bool("in_reach"));
            Label(world, "Sign Label", new Vector3(-7.5f, 1.9f, -1.5f), "THE ARCHIVE", new Color(0.3f, 0.2f, 0.12f));
            Prop(b, world, "Fountain", new Vector3(0.5f, 0.35f, 9.5f), new Vector3(2.4f, 0.7f, 2.4f), new Color(0.35f, 0.75f, 0.8f), PrimitiveType.Cylinder);
            var pip = Npc(b, prefab, "Pip", new Vector3(-1.2f, 0, 8.6f), new Color(0.5f, 0.85f, 0.45f));
            DemoCast.Dress(pip, "Civilian");
            pip.transform.rotation = Quaternion.LookRotation(Vector3.right);
            pip.AddComponent<StrandSpeaker>().Color = new Color(0.45f, 0.85f, 0.4f);
            var tess = Npc(b, prefab, "Tess", new Vector3(2.2f, 0, 8.6f), new Color(0.9f, 0.45f, 0.7f), reach: false);
            DemoCast.Dress(tess, "Healer");
            tess.transform.rotation = Quaternion.LookRotation(Vector3.left);
            tess.AddComponent<StrandSpeaker>().Color = new Color(0.95f, 0.45f, 0.75f);

            // ---- pads that switch the style for good
            var looks = new[] { ("Classic", new Color(0.65f, 0.55f, 0.98f)), ("Chat", new Color(0.4f, 0.75f, 1f)), ("Pixel", new Color(0.95f, 0.95f, 0.95f)), ("Neon", new Color(0.13f, 0.83f, 0.93f)) };
            for (int i = 0; i < looks.Length; i++)
            {
                var (title, color) = looks[i];
                var at = new Vector3(-6f + i * 4f, 0, -9.5f);
                var pad = b.Primitive(PrimitiveType.Cylinder, title + " Pad", at + new Vector3(0, 0.05f, 0), new Vector3(2.4f, 0.05f, 2.4f), b.Material("Dialogue " + title, color, 0.4f), world);
                Object.DestroyImmediate(pad.GetComponent<Collider>());
                var box = pad.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(0.9f, 40f, 0.9f);   // in the disc's own scale: 2.2 m wide, 2 m tall
                box.center = new Vector3(0, 19f, 0);
                Label(world, title + " Pad Label", at + new Vector3(0, 0.9f, -1.5f), title, color * 0.6f);
            }

            Cameras(player);
            var walking = character.Player as PlayerDirectional;
            DemoHelp.Show("Dialogue",
                HelpRow.Of(walking?.move ?? "wasd", "walk"),
                HelpRow.Of(Talk, "talk to whoever is near"),
                HelpRow.Of("<Keyboard>/space", "finish the line, go on"),
                HelpRow.Words("1-9", "pick an answer"),
                HelpRow.Of("<Keyboard>/h", "history of the talk"),
                HelpRow.Of("<Mouse>/rightButton", "hold: turn the camera"),
                HelpRow.Words("Rook", "needs a password"),
                HelpRow.Words("Pads", "change the box style"));

            AssetDatabase.SaveAssets();
            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder);
            b.SaveScene(scene, Scene);
            Selection.activeGameObject = player;
            Debug.Log("[Strand] The Dialogue demo created at " + Scene + ". Press Play and talk to Mira.");
        }

        static T Asset<T>(DemoBuilder b, string name) where T : ScriptableObject
        {
            string path = $"{b.Sub("Dialogue")}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>The demo character, standing still (no player input), facing the player's start, with a reach zone.</summary>
        static GameObject Npc(DemoBuilder b, GameObject? prefab, string name, Vector3 at, Color color, bool reach = true)
        {
            var go = DemoCharacter.Character(b, name, at, color, prefab);
            go.tag = "Untagged";
            go.transform.rotation = Quaternion.LookRotation(new Vector3(0, 0, -5f) - at);
            var character = go.GetComponent<StrandCharacter>();
            character.PlayerControlled = false;
            character.Footsteps.enabled = false;
            DemoCharacter.Keep(character);
            if (reach)
            {
                Reach(go, new Vector3(0, 1, 0), 2.3f);
                DemoBuilder.Locals(go, DemoBuilder.Bool("in_reach"));
            }
            if (PrefabUtility.IsPartOfPrefabInstance(go)) PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            return go;
        }

        /// <summary>A trigger on the object itself: Unity sends trigger messages to the collider's own GameObject, where the Events are.</summary>
        static void Reach(GameObject go, Vector3 center, float radius)
        {
            var zone = go.AddComponent<SphereCollider>();
            zone.isTrigger = true;
            zone.center = center;
            zone.radius = radius;
        }

        static GameObject Prop(DemoBuilder b, Transform parent, string name, Vector3 at, Vector3 size, Color color, PrimitiveType type = PrimitiveType.Cube) =>
            b.Primitive(type, name, at, size, b.Material("Dialogue " + name, color), parent);

        /// <summary>A fixed shot beside a speaker (offset in its space), looking at its face.</summary>
        static GameObject CloseUp(Transform shots, string name, Transform speaker, Vector3 offset)
        {
            var (shot, type) = Shot<ShotTypeFixed>(shots, name, 32);
            type.lookAt.target.Target = speaker;
            type.lookAt.height = 1.5f;
            type.lookAt.damping = 0.1f;
            var position = speaker.TransformPoint(offset);
            shot.transform.SetPositionAndRotation(position, Quaternion.LookRotation(speaker.position + Vector3.up * 1.5f - position));
            return shot.gameObject;
        }

        static (StrandShotCamera Shot, T Type) Shot<T>(Transform parent, string name, float fov) where T : ShotType, new()
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var shot = go.AddComponent<StrandShotCamera>();
            shot.FieldOfView.Constant = fov;
            return (shot, shot.Use<T>());
        }

        /// <summary>A third-person shot (right mouse turns it, so the cursor stays free for the answers) as the main camera.</summary>
        static void Cameras(GameObject player)
        {
            var (main, third) = Shot<ShotTypeThirdPerson>(GameObject.Find("Shots").transform, "Third Person Shot", 40);
            main.IsMain = true;
            third.thirdPerson.distance.Constant = 8f;
            third.thirdPerson.pivotHeight = 1.2f;
            third.thirdPerson.yaw = 0;
            third.thirdPerson.pitch = 30;
            third.thirdPerson.minPitch = 5;
            third.thirdPerson.maxPitch = 60;
            third.look.mouse = PlayerLook.MouseMode.WhileHeld;
            var camera = UnityEngine.Camera.main;
            if (camera == null) return;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = DemoCharacter.Background;
            camera.fieldOfView = 40;
            camera.nearClipPlane = 0.05f;
            var rotation = Quaternion.Euler(30, 0, 0);
            camera.transform.SetPositionAndRotation(player.transform.position + Vector3.up * 1.2f + rotation * Vector3.back * 8f, rotation);
            camera.gameObject.AddComponent<StrandMainCamera>().LockCursor = false;
        }

        static void Label(Transform parent, string name, Vector3 at, string text, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.rotation = Quaternion.Euler(30, 0, 0);   // facing the camera
            var mesh = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.font = font;
            mesh.text = text;
            color.a = 1;
            mesh.color = color;
            mesh.fontSize = 48;
            mesh.characterSize = 0.05f;
            mesh.fontStyle = FontStyle.Bold;
            mesh.anchor = TextAnchor.MiddleCenter;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        // ---- portraits drawn here, so the demo needs no art

        /// <summary>A 256 px portrait: a face on a round backdrop, its eyes, brows and mouth drawn for a mood. Saved as a sprite.</summary>
        static Sprite Portrait(DemoBuilder b, string who, Color hair, Color backdrop, string mood, bool glasses)
        {
            const int S = 256;
            var pixels = new Color[S * S];
            var skin = new Color(0.96f, 0.8f, 0.67f);
            var ink = new Color(0.16f, 0.12f, 0.14f);
            bool happy = mood == "happy", surprised = mood == "surprised", thinking = mood == "thinking", worried = mood == "worried", stern = mood == "stern";
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    var c = Color.clear;
                    if (Circle(px, py, 128, 128, 124)) c = Color.Lerp(backdrop, backdrop * 0.8f, py / S);
                    if (Circle(px, py, 128, 128, 124))
                    {
                        if (Ellipse(px, py, 128, 10, 92, 60)) c = Color.Lerp(hair, backdrop, 0.45f);          // shoulders
                        if (Ellipse(px, py, 128, 150, 78, 86) && py > 150) c = hair;                            // hair behind
                        if (Ellipse(px, py, 128, 128, 64, 76)) c = skin;                                         // face
                        if (Ellipse(px, py, 128, 186, 70, 34) && py > 176) c = hair;                            // fringe
                        // eyes
                        foreach (int ex in new[] { 104, 152 })
                        {
                            if (happy) { if (Arc(px, py, ex, 128, 10, 2.6f, top: true)) c = ink; }
                            else if (surprised) { if (Circle(px, py, ex, 132, 10)) c = Color.white; if (Circle(px, py, ex, 132, 5)) c = ink; }
                            else if (Circle(px, py, ex, 130, 6)) c = ink;
                            if (glasses && Ring(px, py, ex, 130, 17, 2.4f)) c = ink;
                            // brows
                            float tilt = stern ? (ex < 128 ? -0.35f : 0.35f) : worried ? (ex < 128 ? 0.35f : -0.35f) : thinking && ex > 128 ? 0.25f : 0;
                            float by = (surprised ? 160 : 152) + (px - ex) * tilt;
                            if (Mathf.Abs(px - ex) < 12 && Mathf.Abs(py - by) < 2.6f) c = Color.Lerp(hair, ink, 0.5f);
                        }
                        if (glasses && Mathf.Abs(py - 132) < 1.6f && px > 121 && px < 135) c = ink;
                        // mouth
                        if (happy && Arc(px, py, 128, 98, 18, 2.8f, top: false)) c = ink;
                        if (surprised && Ring(px, py, 128, 92, 8, 2.6f)) c = ink;
                        if ((mood == "neutral" || stern) && Mathf.Abs(py - 94) < 2.2f && Mathf.Abs(px - 128) < 14) c = ink;
                        if (thinking && Mathf.Abs(py - (94 + (px - 128) * 0.25f)) < 2.2f && Mathf.Abs(px - 132) < 12) c = ink;
                        if (worried && Arc(px, py, 128, 84, 14, 2.6f, top: true)) c = ink;
                        if ((happy || surprised) && (Circle(px, py, 92, 108, 9) || Circle(px, py, 164, 108, 9))) c = Color.Lerp(c, new Color(1f, 0.55f, 0.55f), 0.35f);
                    }
                    pixels[y * S + x] = c;
                }
            var texture = new Texture2D(S, S, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply();
            string path = $"{b.Sub("Portraits")}/{who} {mood}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static bool Circle(float x, float y, float cx, float cy, float r) => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r;
        static bool Ellipse(float x, float y, float cx, float cy, float rx, float ry) => (x - cx) * (x - cx) / (rx * rx) + (y - cy) * (y - cy) / (ry * ry) <= 1;
        static bool Ring(float x, float y, float cx, float cy, float r, float width) => Mathf.Abs(Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r) <= width;
        static bool Arc(float x, float y, float cx, float cy, float r, float width, bool top) => Ring(x, y, cx, cy, r, width) && (top ? y > cy + r * 0.3f : y < cy - r * 0.3f);
    }
}
