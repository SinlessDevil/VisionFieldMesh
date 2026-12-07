using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Code.Editors
{
    public class PrefabSetupEditorWindow : EditorWindow
    {
        [SerializeField] private GameObject _rootObject;

        [SerializeField] private Material _targetMaterial;
        [SerializeField] private bool _overrideAllSlots = true;
        [SerializeField, Min(0)] private int _targetMaterialIndex;

        [SerializeField] private string _meshNameContains;
        [SerializeField] private Material[] _materialsToApply = new Material[0];

        [SerializeField] private ShadowCastingMode _castShadows = ShadowCastingMode.On;
        [SerializeField] private ReceiveGI _receiveGI = ReceiveGI.Lightmaps;
        [SerializeField] private bool _contributeGI = true;
        [SerializeField] private LightProbeUsage _lightProbes = LightProbeUsage.BlendProbes;
        [SerializeField] private MotionVectorGenerationMode _motionVectors = MotionVectorGenerationMode.Object;
        [SerializeField] private bool _dynamicOcclusion = true;

        [SerializeField] private ColliderType _colliderType;
        [SerializeField] private bool _removeExistingColliders = true;

        private SerializedObject _serializedWindow;
        private Vector2 _scroll;

        [MenuItem("Tools/Prefab Batch Editor Window")]
        private static void OpenWindow() => GetWindow<PrefabSetupEditorWindow>("Prefab Batch Editor").Show();

        private void OnEnable() => _serializedWindow = new SerializedObject(this);

        private void OnGUI()
        {
            _serializedWindow.Update();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            Section("Root Object");
            Field(nameof(_rootObject), "Target Prefab or Scene Object");

            Section("Set Material To Children");
            Field(nameof(_targetMaterial), "Target Material");
            Field(nameof(_overrideAllSlots), "Override All Material Slots");
            if (!_overrideAllSlots)
                Field(nameof(_targetMaterialIndex), "Target Material Slot Index");
            if (GUILayout.Button("Apply Material To Children"))
                ApplyMaterialToChildren();

            Section("Set Random Material for Matching Mesh");
            Field(nameof(_meshNameContains), "Mesh Name Contains");
            Field(nameof(_materialsToApply), "Possible Materials");
            if (GUILayout.Button("Apply Random Material To Matching Meshes"))
                ApplyRandomMaterialToMatchingMeshNames();

            Section("Configure MeshRenderer Settings");
            Field(nameof(_castShadows), "Cast Shadows");
            Field(nameof(_receiveGI), "Receive Global Illumination");
            Field(nameof(_contributeGI), "Contribute Global Illumination");
            Field(nameof(_lightProbes), "Light Probes");
            Field(nameof(_motionVectors), "Motion Vectors");
            Field(nameof(_dynamicOcclusion), "Dynamic Occlusion");
            if (GUILayout.Button("Apply Renderer Settings"))
                ApplyRendererSettings();

            Section("Add Collider To Meshes");
            Field(nameof(_colliderType), "Collider Type");
            Field(nameof(_removeExistingColliders), "Remove Existing Colliders First");
            if (GUILayout.Button("Add Colliders To Meshes"))
                AddCollidersToMeshes();

            EditorGUILayout.EndScrollView();
            _serializedWindow.ApplyModifiedProperties();
        }

        private static void Section(string title)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }

        private void Field(string propertyName, string label) =>
            EditorGUILayout.PropertyField(_serializedWindow.FindProperty(propertyName), new GUIContent(label), true);

        private void ApplyMaterialToChildren()
        {
            if (_targetMaterial == null || _rootObject == null)
            {
                Debug.LogError("Please assign both a material and a root object.");
                return;
            }

            int count = 0;
            MeshRenderer[] meshRenderers = _rootObject.GetComponentsInChildren<MeshRenderer>(true);
            SkinnedMeshRenderer[] skinnedRenderers = _rootObject.GetComponentsInChildren<SkinnedMeshRenderer>(true);

            foreach (Renderer renderer in meshRenderers.Cast<Renderer>().Concat(skinnedRenderers))
            {
                Material[] materials = renderer.sharedMaterials;

                if (_overrideAllSlots)
                {
                    for (int i = 0; i < materials.Length; i++)
                        materials[i] = _targetMaterial;
                }
                else if (_targetMaterialIndex < materials.Length)
                {
                    materials[_targetMaterialIndex] = _targetMaterial;
                }

                Undo.RecordObject(renderer, "Apply Material");
                renderer.sharedMaterials = materials;
                count++;
            }

            Debug.Log($"Replaced materials in {count} renderers under '{_rootObject.name}'.");
        }

        private void ApplyRandomMaterialToMatchingMeshNames()
        {
            if (string.IsNullOrWhiteSpace(_meshNameContains) || _rootObject == null || _materialsToApply.Length == 0)
            {
                Debug.LogError("Please assign a mesh name, root object, and at least one material.");
                return;
            }

            int count = 0;
            foreach (MeshFilter meshFilter in _rootObject.GetComponentsInChildren<MeshFilter>(true))
            {
                if (meshFilter.sharedMesh == null || !meshFilter.sharedMesh.name.Contains(_meshNameContains))
                    continue;

                Renderer renderer = meshFilter.GetComponent<Renderer>();
                if (renderer == null)
                    continue;

                ApplyRandomMaterialToRenderer(renderer);
                count++;
            }

            foreach (SkinnedMeshRenderer skinnedMeshRenderer in _rootObject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skinnedMeshRenderer.sharedMesh == null || !skinnedMeshRenderer.sharedMesh.name.Contains(_meshNameContains))
                    continue;

                ApplyRandomMaterialToRenderer(skinnedMeshRenderer);
                count++;
            }

            Debug.Log($"Replaced materials in {count} renderers where mesh name contains '{_meshNameContains}'.");
        }

        private void ApplyRandomMaterialToRenderer(Renderer renderer)
        {
            Material randomMaterial = _materialsToApply[Random.Range(0, _materialsToApply.Length)];
            Material[] materials = renderer.sharedMaterials;

            for (int i = 0; i < materials.Length; i++)
                materials[i] = randomMaterial;

            Undo.RecordObject(renderer, "Apply Random Material");
            renderer.sharedMaterials = materials;
        }

        private void ApplyRendererSettings()
        {
            if (_rootObject == null)
            {
                Debug.LogError("Assign a root object for MeshRenderer settings.");
                return;
            }

            MeshRenderer[] renderers = _rootObject.GetComponentsInChildren<MeshRenderer>(true);
            foreach (MeshRenderer renderer in renderers)
            {
                Undo.RecordObjects(new Object[] { renderer, renderer.gameObject }, "Apply Renderer Settings");
                renderer.shadowCastingMode = _castShadows;
                renderer.receiveGI = _receiveGI;
                renderer.allowOcclusionWhenDynamic = _dynamicOcclusion;
                renderer.motionVectorGenerationMode = _motionVectors;
                renderer.lightProbeUsage = _lightProbes;
                renderer.receiveShadows = true;
                renderer.gameObject.isStatic = _contributeGI;
            }

            Debug.Log($"Applied MeshRenderer settings to {renderers.Length} objects under '{_rootObject.name}'.");
        }

        private void AddCollidersToMeshes()
        {
            if (_rootObject == null)
            {
                Debug.LogError("Assign a root object first.");
                return;
            }

            MeshFilter[] meshFilters = _rootObject.GetComponentsInChildren<MeshFilter>(true);
            foreach (MeshFilter meshFilter in meshFilters)
            {
                GameObject target = meshFilter.gameObject;

                if (_removeExistingColliders)
                {
                    foreach (Collider collider in target.GetComponents<Collider>())
                        Undo.DestroyObjectImmediate(collider);
                }

                switch (_colliderType)
                {
                    case ColliderType.Box:
                        Undo.AddComponent<BoxCollider>(target);
                        break;
                    case ColliderType.Sphere:
                        Undo.AddComponent<SphereCollider>(target);
                        break;
                    case ColliderType.Capsule:
                        Undo.AddComponent<CapsuleCollider>(target);
                        break;
                    case ColliderType.Mesh:
                        MeshCollider meshCollider = Undo.AddComponent<MeshCollider>(target);
                        meshCollider.sharedMesh = meshFilter.sharedMesh;
                        meshCollider.convex = false;
                        break;
                }
            }

            Debug.Log($"Added {_colliderType} to {meshFilters.Length} mesh objects under '{_rootObject.name}'.");
        }
    }

    public enum ColliderType
    {
        Box,
        Sphere,
        Capsule,
        Mesh
    }
}
