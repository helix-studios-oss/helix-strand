#nullable enable
using UnityEngine;

namespace Strand.Modules.Stats
{
    /// <summary>
    /// A small bar above an object that shows how full one of its attributes is (health by default).
    /// It faces the camera and needs no UI package.
    /// </summary>
    [AddComponentMenu("Strand/Health Bar")]
    [DisallowMultipleComponent]
    public sealed class StrandHealthBar : MonoBehaviour
    {
        [Tooltip("The object with the Strand Stats. Empty: this object or its parents.")]
        [SerializeField] StrandStats? stats = null;

        [SerializeField] string attribute = "health";

        [Tooltip("Height above the object's position, in meters.")]
        [SerializeField] float height = 2.2f;

        [SerializeField] Vector2 size = new Vector2(1f, 0.12f);
        [SerializeField] Color fill = new Color(0.36f, 0.86f, 0.42f);
        [SerializeField] Color low = new Color(0.95f, 0.3f, 0.3f);
        [SerializeField] Color back = new Color(0f, 0f, 0f, 0.6f);

        [Tooltip("Hidden while the attribute is full.")]
        [SerializeField] bool hideWhenFull = false;

        [Tooltip("Hidden once the attribute is empty (dead).")]
        [SerializeField] bool hideWhenEmpty = true;

        Transform? root;
        Transform? bar;
        Material? backMaterial;
        Material? fillMaterial;

        public string Attribute { get => attribute; set => attribute = value; }

        void Start()
        {
            if (stats == null) stats = GetComponentInParent<StrandStats>();
            root = new GameObject("Health Bar").transform;
            root.SetParent(transform, false);
            backMaterial = MakeMaterial(back);
            fillMaterial = MakeMaterial(fill);
            Quad("Back", backMaterial, 0f);
            bar = Quad("Fill", fillMaterial, -0.001f);
        }

        Transform Quad(string name, Material material, float z)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            var collider = quad.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            quad.transform.SetParent(root, false);
            quad.transform.localPosition = new Vector3(0f, 0f, z);
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);
            return quad.transform;
        }

        static Material MakeMaterial(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            var material = new Material(shader) { color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (color.a < 1f && material.HasProperty("_Surface"))
            {
                material.SetFloat("_Surface", 1f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            return material;
        }

        void LateUpdate()
        {
            if (root == null || bar == null || stats == null) return;
            float f = Mathf.Clamp01(stats.Fraction(attribute));
            bool hidden = (hideWhenFull && f >= 0.999f) || (hideWhenEmpty && f <= 0f);
            if (root.gameObject.activeSelf == hidden) root.gameObject.SetActive(!hidden);
            if (hidden) return;
            root.position = transform.position + Vector3.up * height;
            var cam = Camera.main;
            if (cam != null) root.rotation = Quaternion.LookRotation(root.position - cam.transform.position, cam.transform.up);
            bar.localScale = new Vector3(size.x * f, size.y, 1f);
            bar.localPosition = new Vector3(-size.x * (1f - f) / 2f, 0f, -0.001f);
            var color = Color.Lerp(low, fill, Mathf.InverseLerp(0.2f, 0.6f, f));
            if (fillMaterial != null)
            {
                fillMaterial.color = color;
                if (fillMaterial.HasProperty("_BaseColor")) fillMaterial.SetColor("_BaseColor", color);
            }
        }

        void OnDestroy()
        {
            if (backMaterial != null) Destroy(backMaterial);
            if (fillMaterial != null) Destroy(fillMaterial);
        }
    }
}
