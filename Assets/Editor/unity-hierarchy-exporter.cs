using UnityEngine;
using UnityEditor;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Reflection;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.SceneManagement; // Added for SceneManager
using UnityEngine.Rendering; // Added for RenderSettings
using UnityEngine.U2D; // Added for SpriteAtlas

public class SceneHierarchyExporter : EditorWindow
{
    private bool exportTransforms = true;
    private bool exportComponents = true;
    private bool exportReferences = true;
    private bool exportUIElements = true;
    private bool exportMaterials = true;
    private bool exportScripts = true;
    private bool prettyPrint = true;
    private string exportPath = "Assets/SceneExport.json";
    private Vector2 scrollPosition;
    private int indentSize = 2;
    private bool includeInactiveObjects = true;
    private bool logToConsole = false;
    private bool includeSceneSettings = true;
    private int maxDepth = -1; // -1 means no limit
    private int maxComponentsPerGameObject = -1; // -1 means no limit
    private bool limitLargeArrays = true;
    private int maxArrayElements = 50;

    [MenuItem("Tools/Scene Hierarchy Exporter")]
    public static void ShowWindow()
    {
        GetWindow<SceneHierarchyExporter>("Scene Exporter");
    }

    void OnGUI()
    {
        GUILayout.Label("Scene Hierarchy Export Settings", EditorStyles.boldLabel);

        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Export Content", EditorStyles.boldLabel);
        exportTransforms = EditorGUILayout.Toggle("Export Transforms", exportTransforms);
        exportComponents = EditorGUILayout.Toggle("Export Components", exportComponents);
        exportReferences = EditorGUILayout.Toggle("Export References", exportReferences);
        exportUIElements = EditorGUILayout.Toggle("Export UI Elements", exportUIElements);
        exportMaterials = EditorGUILayout.Toggle("Export Materials", exportMaterials);
        exportScripts = EditorGUILayout.Toggle("Export MonoBehaviour Fields", exportScripts);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Export Settings", EditorStyles.boldLabel);
        prettyPrint = EditorGUILayout.Toggle("Pretty Print JSON", prettyPrint);
        indentSize = EditorGUILayout.IntSlider("Indent Size", indentSize, 0, 8);
        includeInactiveObjects = EditorGUILayout.Toggle("Include Inactive Objects", includeInactiveObjects);
        includeSceneSettings = EditorGUILayout.Toggle("Include Scene Settings", includeSceneSettings);
        logToConsole = EditorGUILayout.Toggle("Log to Console", logToConsole);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Performance Settings", EditorStyles.boldLabel);
        maxDepth = EditorGUILayout.IntField("Max Hierarchy Depth (-1 = unlimited)", maxDepth);
        maxComponentsPerGameObject = EditorGUILayout.IntField("Max Components Per GameObject (-1 = unlimited)", maxComponentsPerGameObject);
        limitLargeArrays = EditorGUILayout.Toggle("Limit Large Arrays", limitLargeArrays);
        if (limitLargeArrays)
        {
            EditorGUI.indentLevel++;
            maxArrayElements = EditorGUILayout.IntField("Max Array Elements", maxArrayElements);
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Export Path", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        exportPath = EditorGUILayout.TextField("Export Path", exportPath);
        if (GUILayout.Button("Browse", GUILayout.Width(70)))
        {
            string path = EditorUtility.SaveFilePanel("Save Scene Export", "Assets", "SceneExport", "json");
            if (!string.IsNullOrEmpty(path))
            {
                exportPath = path;
                if (exportPath.StartsWith(Application.dataPath))
                {
                    exportPath = "Assets" + exportPath.Substring(Application.dataPath.Length);
                }
            }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Export Active Scene"))
        {
            ExportActiveScene();
        }
        if (GUILayout.Button("Export Selection"))
        {
            ExportSelection();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndScrollView();
    }

    private void ExportActiveScene()
    {
        StringBuilder jsonBuilder = new StringBuilder();
        jsonBuilder.Append("{\n");

        // Add scene information
        Scene activeScene = SceneManager.GetActiveScene();
        jsonBuilder.Append($"{GetIndent(1)}\"sceneName\": \"{EscapeString(activeScene.name)}\",\n");
        jsonBuilder.Append($"{GetIndent(1)}\"sceneIndex\": {activeScene.buildIndex},\n");
        jsonBuilder.Append($"{GetIndent(1)}\"isDirty\": {activeScene.isDirty.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(1)}\"rootGameObjectCount\": {activeScene.rootCount},\n");

        // Add scene settings if enabled
        if (includeSceneSettings)
        {
            ExportSceneSettings(jsonBuilder, 1); // Pass indent level
        }

        // Export hierarchy
        jsonBuilder.Append($"{GetIndent(1)}\"hierarchy\": [\n");
        GameObject[] rootObjects = activeScene.GetRootGameObjects();
        List<GameObject> activeRootObjects = new List<GameObject>();
        foreach (var rootObject in rootObjects)
        {
            if (includeInactiveObjects || rootObject.activeSelf)
            {
                activeRootObjects.Add(rootObject);
            }
        }

        for (int i = 0; i < activeRootObjects.Count; i++)
        {
            GameObject rootObject = activeRootObjects[i];
            ExportGameObject(rootObject, jsonBuilder, 2, 0, i < activeRootObjects.Count - 1); // Pass isLast flag
        }

        jsonBuilder.Append($"{GetIndent(1)}]\n");

        jsonBuilder.Append("}\n");

        WriteToFile(jsonBuilder.ToString());
    }

    private void ExportSelection()
    {
        GameObject[] selectedObjects = Selection.gameObjects;
        if (selectedObjects.Length == 0)
        {
            EditorUtility.DisplayDialog("No Selection", "No GameObjects are selected.", "OK");
            return;
        }

        StringBuilder jsonBuilder = new StringBuilder();
        jsonBuilder.Append("{\n");

        // Add selection information
        jsonBuilder.Append($"{GetIndent(1)}\"selectionType\": \"custom\",\n");
        jsonBuilder.Append($"{GetIndent(1)}\"selectionCount\": {selectedObjects.Length},\n");

        // Export hierarchy
        jsonBuilder.Append($"{GetIndent(1)}\"selection\": [\n");
        List<GameObject> activeSelectedObjects = new List<GameObject>();
        foreach (var selectedObject in selectedObjects)
        {
            if (includeInactiveObjects || selectedObject.activeSelf)
            {
                activeSelectedObjects.Add(selectedObject);
            }
        }

        for (int i = 0; i < activeSelectedObjects.Count; i++)
        {
            GameObject selectedObject = activeSelectedObjects[i];
            ExportGameObject(selectedObject, jsonBuilder, 2, 0, i < activeSelectedObjects.Count - 1); // Pass isLast flag
        }
        jsonBuilder.Append($"{GetIndent(1)}]\n");

        jsonBuilder.Append("}\n");

        WriteToFile(jsonBuilder.ToString());
    }

    // Added indentLevel parameter
    private void ExportSceneSettings(StringBuilder jsonBuilder, int indentLevel)
    {
        jsonBuilder.Append($"{GetIndent(indentLevel)}\"sceneSettings\": {{\n");

        // Camera settings
        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"mainCamera\": {{\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"position\": {SerializeVector3(mainCamera.transform.position)},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"rotation\": {SerializeQuaternion(mainCamera.transform.rotation)},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"fieldOfView\": {mainCamera.fieldOfView},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"renderMode\": \"{mainCamera.renderingPath}\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"clearFlags\": \"{mainCamera.clearFlags}\"\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}}},\n");
        }

        // Lighting settings
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"lighting\": {{\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"ambientMode\": \"{RenderSettings.ambientMode}\",\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"ambientIntensity\": {RenderSettings.ambientIntensity},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"ambientLight\": {SerializeColor(RenderSettings.ambientLight)},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"fogEnabled\": {RenderSettings.fog.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"skyboxMaterial\": \"{(RenderSettings.skybox ? RenderSettings.skybox.name : "None")}\"\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}}},\n");

        // Physics settings
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"physics\": {{\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"gravity\": {SerializeVector3(Physics.gravity)},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"defaultSolverIterations\": {Physics.defaultSolverIterations},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"bounceThreshold\": {Physics.bounceThreshold}\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}}}\n");

        jsonBuilder.Append($"{GetIndent(indentLevel)}}},\n");
    }

    // Added isLast parameter for correct comma placement
    private void ExportGameObject(GameObject gameObject, StringBuilder jsonBuilder, int indentLevel, int depth, bool isLast)
    {
        // Check depth limit
        if (maxDepth > 0 && depth > maxDepth)
            return;

        jsonBuilder.Append($"{GetIndent(indentLevel)}{{\n");

        // Basic object info
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"name\": \"{EscapeString(gameObject.name)}\",\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"instanceID\": {gameObject.GetInstanceID()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"active\": {gameObject.activeSelf.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"activeInHierarchy\": {gameObject.activeInHierarchy.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"isStatic\": {gameObject.isStatic.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"tag\": \"{EscapeString(gameObject.tag)}\",\n"); // Escape tag
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"layer\": \"{LayerMask.LayerToName(gameObject.layer)}\",\n");

        // Export transform if enabled
        if (exportTransforms)
        {
            ExportTransform(gameObject.transform, jsonBuilder, indentLevel + 1);
        }

        // Export components if enabled
        if (exportComponents)
        {
            ExportComponents(gameObject, jsonBuilder, indentLevel + 1);
        }

        // Export children
        Transform transform = gameObject.transform;
        List<GameObject> activeChildren = new List<GameObject>();
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform childTransform = transform.GetChild(i);
            if (includeInactiveObjects || childTransform.gameObject.activeSelf)
            {
                activeChildren.Add(childTransform.gameObject);
            }
        }

        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"children\": [\n");
        for (int i = 0; i < activeChildren.Count; i++)
        {
            ExportGameObject(activeChildren[i], jsonBuilder, indentLevel + 2, depth + 1, i < activeChildren.Count - 1); // Recursive call, pass isLast
        }
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}]\n");

        jsonBuilder.Append($"{GetIndent(indentLevel)}{(isLast ? "" : ", ")}\n"); // Add comma if not the last object
    }

    private void ExportTransform(Transform transform, StringBuilder jsonBuilder, int indentLevel)
    {
        jsonBuilder.Append($"{GetIndent(indentLevel)}\"transform\": {{\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"position\": {SerializeVector3(transform.position)},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"localPosition\": {SerializeVector3(transform.localPosition)},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"rotation\": {SerializeQuaternion(transform.rotation)},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"localRotation\": {SerializeQuaternion(transform.localRotation)},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"localEulerAngles\": {SerializeVector3(transform.localEulerAngles)},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"lossyScale\": {SerializeVector3(transform.lossyScale)},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"localScale\": {SerializeVector3(transform.localScale)}\n");
        jsonBuilder.Append($"{GetIndent(indentLevel)}}},\n");
    }

    private void ExportComponents(GameObject gameObject, StringBuilder jsonBuilder, int indentLevel)
    {
        Component[] components = gameObject.GetComponents<Component>();

        // Filter out the Transform component as it's handled separately
        List<Component> exportableComponents = components.Where(c => !(c is Transform)).ToList();

        if (maxComponentsPerGameObject > 0 && exportableComponents.Count > maxComponentsPerGameObject)
        {
            exportableComponents = exportableComponents.Take(maxComponentsPerGameObject).ToList();
        }

        jsonBuilder.Append($"{GetIndent(indentLevel)}\"components\": [\n");

        for (int i = 0; i < exportableComponents.Count; i++)
        {
            Component component = exportableComponents[i];
            if (component == null) continue;

            ExportComponent(component, jsonBuilder, indentLevel + 1, i < exportableComponents.Count - 1); // Pass isLast flag
        }

        jsonBuilder.Append($"{GetIndent(indentLevel)}],\n");
    }

    // Added isLast parameter for correct comma placement
    private void ExportComponent(Component component, StringBuilder jsonBuilder, int indentLevel, bool isLast)
    {
        if (component == null) return;

        jsonBuilder.Append($"{GetIndent(indentLevel)}{{\n");
        // Corrected escaping for literal curly braces in the type line
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"type\": \"{component.GetType().Name}\"{(HasAdditionalComponentData(component) ? "," : "")}\n");

        // Handle specific component types and export their data
        if (component is Renderer renderer && exportMaterials)
        {
            ExportRenderer(renderer, jsonBuilder, indentLevel + 1);
        }
        else if (component is Collider collider)
        {
            ExportCollider(collider, jsonBuilder, indentLevel + 1);
        }
        else if (component is Rigidbody rigidbody)
        {
            ExportRigidbody(rigidbody, jsonBuilder, indentLevel + 1);
        }
        else if (component is Light light)
        {
            ExportLight(light, jsonBuilder, indentLevel + 1);
        }
        else if (component is Camera camera)
        {
            ExportCamera(camera, jsonBuilder, indentLevel + 1);
        }
        else if (component is AudioSource audioSource)
        {
            ExportAudioSource(audioSource, jsonBuilder, indentLevel + 1);
        }
        else if (exportUIElements && component is RectTransform rectTransform)
        {
            // RectTransform is handled within GameObject export, skip here
        }
        else if (exportUIElements && component is Graphic graphic)
        {
            ExportGraphic(graphic, jsonBuilder, indentLevel + 1);
        }
        else if (exportUIElements && component is CanvasGroup canvasGroup)
        {
            ExportCanvasGroup(canvasGroup, jsonBuilder, indentLevel + 1);
        }
        else if (exportUIElements && component is Canvas canvas)
        {
            ExportCanvas(canvas, jsonBuilder, indentLevel + 1);
        }
        else if (exportUIElements && component is Selectable selectable)
        {
            ExportSelectable(selectable, jsonBuilder, indentLevel + 1);
        }
        else if (exportUIElements && component is LayoutGroup layoutGroup) // Added LayoutGroup export
        {
            ExportLayoutGroup(layoutGroup, jsonBuilder, indentLevel + 1);
        }
        else if (exportScripts && component is MonoBehaviour monoBehaviour)
        {
            ExportMonoBehaviour(monoBehaviour, jsonBuilder, indentLevel + 1);
        }
        // Add more component types as needed

        jsonBuilder.Append($"{GetIndent(indentLevel)}{(isLast ? "" : ", ")}\n"); // Add comma if not the last component
    }

    // Helper to check if a component has additional data to export beyond its type
    private bool HasAdditionalComponentData(Component component)
    {
        if (component is Renderer && exportMaterials) return true;
        if (component is Collider) return true;
        if (component is Rigidbody) return true;
        if (component is Light) return true;
        if (component is Camera) return true;
        if (component is AudioSource) return true;
        if (exportUIElements && (component is Graphic || component is CanvasGroup || component is Canvas || component is Selectable || component is LayoutGroup)) return true; // Include LayoutGroup
        if (exportScripts && component is MonoBehaviour) return true;
        // Add checks for other component types
        return false;
    }


    private void ExportRenderer(Renderer renderer, StringBuilder jsonBuilder, int indentLevel)
    {
        jsonBuilder.Append($"{GetIndent(indentLevel)}\"renderer\": {{\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"enabled\": {renderer.enabled.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"castShadows\": \"{renderer.shadowCastingMode}\",\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"receiveShadows\": {renderer.receiveShadows.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"isVisible\": {renderer.isVisible.ToString().ToLower()},\n");

        // Materials
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"materials\": [\n");

        Material[] materials = renderer.sharedMaterials;
        for (int i = 0; i < materials.Length; i++)
        {
            Material material = materials[i];
            jsonBuilder.Append($"{GetIndent(indentLevel + 2)}{{\n");

            if (material != null)
            {
                jsonBuilder.Append($"{GetIndent(indentLevel + 3)}\"name\": \"{EscapeString(material.name)}\",\n"); // Escape material name
                jsonBuilder.Append($"{GetIndent(indentLevel + 3)}\"shader\": \"{EscapeString(material.shader.name)}\",\n"); // Escape shader name

                // Main texture
                if (material.mainTexture != null)
                {
                    jsonBuilder.Append($"{GetIndent(indentLevel + 3)}\"mainTexture\": \"{EscapeString(material.mainTexture.name)}\",\n"); // Escape texture name
                }

                // Main color
                if (material.HasProperty("_Color"))
                {
                    jsonBuilder.Append($"{GetIndent(indentLevel + 3)}\"color\": {SerializeColor(material.color)},\n");
                }

                jsonBuilder.Append($"{GetIndent(indentLevel + 3)}\"renderQueue\": {material.renderQueue}\n");
            }
            else
            {
                jsonBuilder.Append($"{GetIndent(indentLevel + 3)}\"name\": \"null\"\n");
            }

            jsonBuilder.Append($"{GetIndent(indentLevel + 2)}}}{(i < materials.Length - 1 ? "," : "")}\n");
        }

        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}]\n");
        jsonBuilder.Append($"{GetIndent(indentLevel)}}}\n"); // Removed trailing comma here, comma is handled in ExportComponent
    }

    private void ExportCollider(Collider collider, StringBuilder jsonBuilder, int indentLevel)
    {
        jsonBuilder.Append($"{GetIndent(indentLevel)}\"collider\": {{\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"enabled\": {collider.enabled.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"isTrigger\": {collider.isTrigger.ToString().ToLower()},\n");

        if (collider is BoxCollider boxCollider)
        {
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"colliderType\": \"BoxCollider\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"center\": {SerializeVector3(boxCollider.center)},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"size\": {SerializeVector3(boxCollider.size)}\n");
        }
        else if (collider is SphereCollider sphereCollider)
        {
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"colliderType\": \"SphereCollider\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"center\": {SerializeVector3(sphereCollider.center)},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"radius\": {sphereCollider.radius}\n");
        }
        else if (collider is CapsuleCollider capsuleCollider)
        {
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"colliderType\": \"CapsuleCollider\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"center\": {SerializeVector3(capsuleCollider.center)},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"radius\": {capsuleCollider.radius},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"height\": {capsuleCollider.height},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"direction\": {capsuleCollider.direction}\n");
        }
        else if (collider is MeshCollider meshCollider)
        {
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"colliderType\": \"MeshCollider\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"convex\": {meshCollider.convex.ToString().ToLower()},\n");

            if (meshCollider.sharedMesh != null)
                jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"meshName\": \"{EscapeString(meshCollider.sharedMesh.name)}\"\n"); // Escape mesh name
            else
                jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"meshName\": null\n");
        }
        else
        {
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"colliderType\": \"{collider.GetType().Name}\"\n");
        }

        jsonBuilder.Append($"{GetIndent(indentLevel)}}}\n"); // Removed trailing comma here, comma is handled in ExportComponent
    }

    private void ExportRigidbody(Rigidbody rigidbody, StringBuilder jsonBuilder, int indentLevel)
    {
        jsonBuilder.Append($"{GetIndent(indentLevel)}\"rigidbody\": {{\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"mass\": {rigidbody.mass},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"drag\": {rigidbody.linearDamping},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"angularDrag\": {rigidbody.angularDamping},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"useGravity\": {rigidbody.useGravity.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"isKinematic\": {rigidbody.isKinematic.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"interpolation\": \"{rigidbody.interpolation}\",\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"collisionDetectionMode\": \"{rigidbody.collisionDetectionMode}\",\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"constraints\": \"{rigidbody.constraints}\"\n");
        jsonBuilder.Append($"{GetIndent(indentLevel)}}}\n"); // Removed trailing comma here, comma is handled in ExportComponent
    }

    private void ExportLight(Light light, StringBuilder jsonBuilder, int indentLevel)
    {
        jsonBuilder.Append($"{GetIndent(indentLevel)}\"light\": {{\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"type\": \"{light.type}\",\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"color\": {SerializeColor(light.color)},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"intensity\": {light.intensity},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"range\": {light.range},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"spotAngle\": {light.spotAngle},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"shadows\": \"{light.shadows}\",\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"shadowStrength\": {light.shadowStrength},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"shadowBias\": {light.shadowBias},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"shadowNormalBias\": {light.shadowNormalBias},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"shadowNearPlane\": {light.shadowNearPlane}\n");
        jsonBuilder.Append($"{GetIndent(indentLevel)}}}\n"); // Removed trailing comma here, comma is handled in ExportComponent
    }

    private void ExportCamera(Camera camera, StringBuilder jsonBuilder, int indentLevel)
    {
        jsonBuilder.Append($"{GetIndent(indentLevel)}\"camera\": {{\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"clearFlags\": \"{camera.clearFlags}\",\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"backgroundColor\": {SerializeColor(camera.backgroundColor)},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"cullingMask\": {camera.cullingMask},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"orthographic\": {camera.orthographic.ToString().ToLower()},\n");

        if (camera.orthographic)
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"orthographicSize\": {camera.orthographicSize},\n");
        else
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"fieldOfView\": {camera.fieldOfView},\n");

        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"nearClipPlane\": {camera.nearClipPlane},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"farClipPlane\": {camera.farClipPlane},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"depth\": {camera.depth},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"renderingPath\": \"{camera.renderingPath}\",\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"useOcclusionCulling\": {camera.useOcclusionCulling.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"allowHDR\": {camera.allowHDR.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"allowMSAA\": {camera.allowMSAA.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"allowDynamicResolution\": {camera.allowDynamicResolution.ToString().ToLower()}\n");
        jsonBuilder.Append($"{GetIndent(indentLevel)}}}\n"); // Removed trailing comma here, comma is handled in ExportComponent
    }

    private void ExportAudioSource(AudioSource audioSource, StringBuilder jsonBuilder, int indentLevel)
    {
        jsonBuilder.Append($"{GetIndent(indentLevel)}\"audioSource\": {{\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"clip\": \"{(audioSource.clip ? EscapeString(audioSource.clip.name) : "null")}\",\n"); // Escape clip name
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"playOnAwake\": {audioSource.playOnAwake.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"loop\": {audioSource.loop.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"volume\": {audioSource.volume},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"pitch\": {audioSource.pitch},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"spatialBlend\": {audioSource.spatialBlend},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"minDistance\": {audioSource.minDistance},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"maxDistance\": {audioSource.maxDistance},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"rolloffMode\": \"{audioSource.rolloffMode}\"\n");
        jsonBuilder.Append($"{GetIndent(indentLevel)}}}\n"); // Removed trailing comma here, comma is handled in ExportComponent
    }

    private void ExportRectTransform(RectTransform rectTransform, StringBuilder jsonBuilder, int indentLevel)
    {
        jsonBuilder.Append($"{GetIndent(indentLevel)}\"rectTransform\": {{\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"anchorMin\": {SerializeVector2(rectTransform.anchorMin)},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"anchorMax\": {SerializeVector2(rectTransform.anchorMax)},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"pivot\": {SerializeVector2(rectTransform.pivot)},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"anchoredPosition\": {SerializeVector2(rectTransform.anchoredPosition)},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"sizeDelta\": {SerializeVector2(rectTransform.sizeDelta)},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"rect\": {{\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"x\": {rectTransform.rect.x},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"y\": {rectTransform.rect.y},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"width\": {rectTransform.rect.width},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"height\": {rectTransform.rect.height}\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}}}\n");
        jsonBuilder.Append($"{GetIndent(indentLevel)}}}\n"); // Removed trailing comma here, comma is handled in ExportComponent
    }

    private void ExportGraphic(Graphic graphic, StringBuilder jsonBuilder, int indentLevel)
    {
        jsonBuilder.Append($"{GetIndent(indentLevel)}\"graphic\": {{\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"color\": {SerializeColor(graphic.color)},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"raycastTarget\": {graphic.raycastTarget.ToString().ToLower()}\n"); // Removed trailing comma

        if (graphic is Image image)
        {
            jsonBuilder.Append($",\n{GetIndent(indentLevel + 1)}\"type\": \"Image\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"fillMethod\": \"{image.fillMethod}\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"fillAmount\": {image.fillAmount},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"fillOrigin\": {image.fillOrigin},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"fillClockwise\": {image.fillClockwise.ToString().ToLower()},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"preserveAspect\": {image.preserveAspect.ToString().ToLower()},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"sprite\": \"{(image.sprite ? EscapeString(image.sprite.name) : "null")}\"\n"); // Escape sprite name
        }
        else if (graphic is Text text)
        {
            jsonBuilder.Append($",\n{GetIndent(indentLevel + 1)}\"type\": \"Text\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"text\": \"{EscapeString(text.text)}\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"font\": \"{(text.font ? EscapeString(text.font.name) : "null")}\",\n"); // Escape font name
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"fontSize\": {text.fontSize},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"fontStyle\": \"{text.fontStyle}\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"alignment\": \"{text.alignment}\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"horizontalOverflow\": \"{text.horizontalOverflow}\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"verticalOverflow\": \"{text.verticalOverflow}\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"bestFit\": {text.resizeTextForBestFit.ToString().ToLower()},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"minSize\": {text.resizeTextMinSize},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"maxSize\": {text.resizeTextMaxSize}\n");
        }
        else
        {
            jsonBuilder.Append($",\n{GetIndent(indentLevel + 1)}\"type\": \"{graphic.GetType().Name}\"\n");
        }

        jsonBuilder.Append($"{GetIndent(indentLevel)}}}\n"); // Removed trailing comma here, comma is handled in ExportComponent
    }

    private void ExportCanvasGroup(CanvasGroup canvasGroup, StringBuilder jsonBuilder, int indentLevel)
    {
        jsonBuilder.Append($"{GetIndent(indentLevel)}\"canvasGroup\": {{\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"alpha\": {canvasGroup.alpha},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"interactable\": {canvasGroup.interactable.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"blocksRaycasts\": {canvasGroup.blocksRaycasts.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"ignoreParentGroups\": {canvasGroup.ignoreParentGroups.ToString().ToLower()}\n");
        jsonBuilder.Append($"{GetIndent(indentLevel)}}}\n"); // Removed trailing comma here, comma is handled in ExportComponent
    }

    private void ExportCanvas(Canvas canvas, StringBuilder jsonBuilder, int indentLevel)
    {
        jsonBuilder.Append($"{GetIndent(indentLevel)}\"canvas\": {{\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"renderMode\": \"{canvas.renderMode}\",\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"pixelPerfect\": {canvas.pixelPerfect.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"sortingOrder\": {canvas.sortingOrder},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"targetDisplay\": {canvas.targetDisplay},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"additionalShaderChannels\": \"{canvas.additionalShaderChannels}\",\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"sortingLayerName\": \"{EscapeString(canvas.sortingLayerName)}\",\n"); // Escape sorting layer name
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"scaleFactor\": {canvas.scaleFactor}\n");
        jsonBuilder.Append($"{GetIndent(indentLevel)}}}\n"); // Removed trailing comma here, comma is handled in ExportComponent
    }

    private void ExportSelectable(Selectable selectable, StringBuilder jsonBuilder, int indentLevel)
    {
        jsonBuilder.Append($"{GetIndent(indentLevel)}\"selectable\": {{\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"interactable\": {selectable.interactable.ToString().ToLower()},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"transition\": \"{selectable.transition}\",\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"navigation\": \"{selectable.navigation.mode}\"\n"); // Removed trailing comma

        // Handle specific selectable types
        if (selectable is Button)
        {
            jsonBuilder.Append($",\n{GetIndent(indentLevel + 1)}\"type\": \"Button\"\n");
            // Add Button specific properties if needed
        }
        else if (selectable is Toggle toggle)
        {
            jsonBuilder.Append($",\n{GetIndent(indentLevel + 1)}\"type\": \"Toggle\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"isOn\": {toggle.isOn.ToString().ToLower()},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"toggleGroup\": \"{(toggle.group ? EscapeString(toggle.group.name) : "null")}\"\n"); // Escape toggle group name
        }
        else if (selectable is Slider slider)
        {
            jsonBuilder.Append($",\n{GetIndent(indentLevel + 1)}\"type\": \"Slider\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"value\": {slider.value},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"minValue\": {slider.minValue},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"maxValue\": {slider.maxValue},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"wholeNumbers\": {slider.wholeNumbers.ToString().ToLower()},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"direction\": \"{slider.direction}\"\n");
        }
        else if (selectable is Scrollbar scrollbar)
        {
            jsonBuilder.Append($",\n{GetIndent(indentLevel + 1)}\"type\": \"Scrollbar\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"value\": {scrollbar.value},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"size\": {scrollbar.size},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"numberOfSteps\": {scrollbar.numberOfSteps},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"direction\": \"{scrollbar.direction}\"\n");
        }
        else if (selectable is InputField inputField)
        {
            jsonBuilder.Append($",\n{GetIndent(indentLevel + 1)}\"type\": \"InputField\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"text\": \"{EscapeString(inputField.text)}\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"contentType\": \"{inputField.contentType}\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"characterLimit\": {inputField.characterLimit},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"readOnly\": {inputField.readOnly.ToString().ToLower()}\n");
        }
        else if (selectable is Dropdown dropdown)
        {
            jsonBuilder.Append($",\n{GetIndent(indentLevel + 1)}\"type\": \"Dropdown\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"value\": {dropdown.value},\n");

            // Options
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"options\": [\n");
            for (int i = 0; i < dropdown.options.Count; i++)
            {
                jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"{EscapeString(dropdown.options[i].text)}\"{(i < dropdown.options.Count - 1 ? "," : "")}\n");
            }
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}]\n");
        }
        else
        {
            jsonBuilder.Append($",\n{GetIndent(indentLevel + 1)}\"type\": \"{selectable.GetType().Name}\"\n");
        }

        jsonBuilder.Append($"{GetIndent(indentLevel)}}}\n"); // Removed trailing comma here, comma is handled in ExportComponent
    }

    // Added LayoutGroup export
    private void ExportLayoutGroup(LayoutGroup layoutGroup, StringBuilder jsonBuilder, int indentLevel)
    {
        jsonBuilder.Append($"{GetIndent(indentLevel)}\"layoutGroup\": {{\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"type\": \"{layoutGroup.GetType().Name}\",\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"padding\": {{\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"left\": {layoutGroup.padding.left},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"right\": {layoutGroup.padding.right},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"top\": {layoutGroup.padding.top},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"bottom\": {layoutGroup.padding.bottom}\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}}},\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"childAlignment\": \"{layoutGroup.childAlignment}\"\n");

        if (layoutGroup is HorizontalOrVerticalLayoutGroup horizVertLayout)
        {
            jsonBuilder.Append($",\n{GetIndent(indentLevel + 1)}\"spacing\": {horizVertLayout.spacing},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"childForceExpandWidth\": {horizVertLayout.childForceExpandWidth.ToString().ToLower()},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"childForceExpandHeight\": {horizVertLayout.childForceExpandHeight.ToString().ToLower()}\n");
        }
        if (layoutGroup is GridLayoutGroup gridLayout)
        {
            jsonBuilder.Append($",\n{GetIndent(indentLevel + 1)}\"cellSize\": {SerializeVector2(gridLayout.cellSize)},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"spacing\": {SerializeVector2(gridLayout.spacing)},\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"startCorner\": \"{gridLayout.startCorner}\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"startAxis\": \"{gridLayout.startAxis}\",\n");
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"constraint\": \"{gridLayout.constraint}\",\n");
            if (gridLayout.constraint == GridLayoutGroup.Constraint.FixedColumnCount)
            {
                jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"constraintCount\": {gridLayout.constraintCount}\n");
            }
            if (gridLayout.constraint == GridLayoutGroup.Constraint.FixedRowCount)
            {
                jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"constraintCount\": {gridLayout.constraintCount}\n");
            }
        }


        jsonBuilder.Append($"{GetIndent(indentLevel)}}}\n"); // Removed trailing comma here, comma is handled in ExportComponent
    }


    private void ExportMonoBehaviour(MonoBehaviour monoBehaviour, StringBuilder jsonBuilder, int indentLevel)
    {
        jsonBuilder.Append($"{GetIndent(indentLevel)}\"monoBehaviour\": {{\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"scriptName\": \"{EscapeString(monoBehaviour.GetType().Name)}\",\n"); // Escape script name
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"enabled\": {monoBehaviour.enabled.ToString().ToLower()},\n");

        // Export serialized fields
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"fields\": {{\n");

        SerializedObject serializedObject = new SerializedObject(monoBehaviour);
        SerializedProperty property = serializedObject.GetIterator();
        bool first = true;

        // Skip the first property (Script reference)
        if (property.NextVisible(true))
        {
            while (property.NextVisible(false))
            {
                if (!first)
                {
                    jsonBuilder.Append(",\n");
                }

                SerializeProperty(property, jsonBuilder, indentLevel + 2);
                first = false;
            }
        }

        jsonBuilder.Append("\n");
        jsonBuilder.Append($"{GetIndent(indentLevel + 1)}}}\n");
        jsonBuilder.Append($"{GetIndent(indentLevel)}}}\n"); // Removed trailing comma here, comma is handled in ExportComponent
    }

    private void SerializeProperty(SerializedProperty property, StringBuilder jsonBuilder, int indentLevel)
    {
        jsonBuilder.Append($"{GetIndent(indentLevel)}\"{EscapeString(property.name)}\": "); // Escape property name

        switch (property.propertyType)
        {
            case SerializedPropertyType.Integer:
                jsonBuilder.Append(property.intValue);
                break;
            case SerializedPropertyType.Boolean:
                jsonBuilder.Append(property.boolValue.ToString().ToLower());
                break;
            case SerializedPropertyType.Float:
                jsonBuilder.Append(property.floatValue);
                break;
            case SerializedPropertyType.String:
                jsonBuilder.Append($"\"{EscapeString(property.stringValue)}\"");
                break;
            case SerializedPropertyType.Color:
                jsonBuilder.Append(SerializeColor(property.colorValue));
                break;
            case SerializedPropertyType.Vector2:
                jsonBuilder.Append(SerializeVector2(property.vector2Value));
                break;
            case SerializedPropertyType.Vector3:
                jsonBuilder.Append(SerializeVector3(property.vector3Value));
                break;
            case SerializedPropertyType.Vector4:
                jsonBuilder.Append(SerializeVector4(property.vector4Value));
                break;
            case SerializedPropertyType.Quaternion:
                Vector4 vec4 = new Vector4(
                    property.quaternionValue.x,
                    property.quaternionValue.y,
                    property.quaternionValue.z,
                    property.quaternionValue.w
                );
                jsonBuilder.Append(SerializeVector4(vec4));
                break;
            case SerializedPropertyType.Rect:
                Rect rect = property.rectValue;
                // Corrected escaping for literal curly braces
                jsonBuilder.Append($"{{ \"x\": {rect.x}, \"y\": {rect.y}, \"width\": {rect.width}, \"height\": {rect.height} }}");
                break;
            case SerializedPropertyType.Bounds:
                Bounds bounds = property.boundsValue;
                // Corrected escaping for literal curly braces
                jsonBuilder.Append($"{{ \"center\": {SerializeVector3(bounds.center)}, \"size\": {SerializeVector3(bounds.size)} }}");
                break;
            case SerializedPropertyType.ObjectReference:
                if (property.objectReferenceValue != null)
                {
                    // Corrected escaping for literal curly braces
                    jsonBuilder.Append($"{{ \"name\": \"{EscapeString(property.objectReferenceValue.name)}\", \"instanceID\": {property.objectReferenceValue.GetInstanceID()}, \"type\": \"{EscapeString(property.objectReferenceValue.GetType().Name)}\" }}"); // Escape name and type
                }
                else
                {
                    jsonBuilder.Append("null");
                }
                break;
            case SerializedPropertyType.Enum:
                jsonBuilder.Append($"\"{EscapeString(property.enumDisplayNames[property.enumValueIndex])}\""); // Escape enum name
                break;
            case SerializedPropertyType.ArraySize:
                jsonBuilder.Append(property.intValue);
                break;
            case SerializedPropertyType.Generic:
                if (property.isArray)
                {
                    SerializeArray(property, jsonBuilder, indentLevel);
                }
                else
                {
                    // Handle other generic types if needed, for now represent as empty object
                    // Corrected escaping for literal curly braces
                    jsonBuilder.Append("{{}}");
                }
                break;
            // Add more cases for other SerializedPropertyType values as needed
            default:
                jsonBuilder.Append($"\"Unknown type: {property.propertyType}\"");
                break;
        }
    }

    private void SerializeArray(SerializedProperty arrayProperty, StringBuilder jsonBuilder, int indentLevel)
    {
        jsonBuilder.Append("[\n");

        int arraySize = arrayProperty.arraySize;
        if (limitLargeArrays && arraySize > maxArrayElements)
        {
            arraySize = maxArrayElements;
        }

        for (int i = 0; i < arraySize; i++)
        {
            SerializedProperty element = arrayProperty.GetArrayElementAtIndex(i);

            jsonBuilder.Append(GetIndent(indentLevel + 1));

            // Handle complex elements (like structs or classes) within the array
            if (element.propertyType == SerializedPropertyType.Generic && !element.isArray)
            {
                // Corrected escaping for literal curly braces
                jsonBuilder.Append("{{\n");

                SerializedProperty prop = element.Copy();
                SerializedProperty endProp = prop.GetEndProperty();

                bool first = true;
                if (prop.NextVisible(true))
                {
                    do
                    {
                        if (SerializedProperty.EqualContents(prop, endProp))
                            break;

                        if (!first)
                            jsonBuilder.Append(",\n");

                        jsonBuilder.Append($"{GetIndent(indentLevel + 2)}\"{EscapeString(prop.name)}\": "); // Escape property name

                        // Recursively serialize nested properties
                        if (prop.propertyType == SerializedPropertyType.Generic && !prop.isArray)
                        {
                            // Handle nested generic types, represent as empty object for now
                            // Corrected escaping for literal curly braces
                            jsonBuilder.Append("{{}}");
                        }
                        else
                        {
                            SerializePropertyValue(prop, jsonBuilder, indentLevel + 2);
                        }

                        first = false;
                    }
                    while (prop.NextVisible(false));
                }

                jsonBuilder.Append("\n");
                // Corrected escaping for literal curly braces
                jsonBuilder.Append($"{GetIndent(indentLevel + 1)}}}}}");
            }
            else
            {
                SerializePropertyValue(element, jsonBuilder, indentLevel + 1);
            }

            if (i < arraySize - 1)
                jsonBuilder.Append(",");

            jsonBuilder.Append("\n");
        }

        if (limitLargeArrays && arrayProperty.arraySize > maxArrayElements)
        {
            jsonBuilder.Append($"{GetIndent(indentLevel + 1)}\"...({arrayProperty.arraySize - maxArrayElements} more elements)\"\n");
        }

        jsonBuilder.Append($"{GetIndent(indentLevel)}]");
    }

    private void SerializePropertyValue(SerializedProperty property, StringBuilder jsonBuilder, int indentLevel)
    {
        switch (property.propertyType)
        {
            case SerializedPropertyType.Integer:
                jsonBuilder.Append(property.intValue);
                break;
            case SerializedPropertyType.Boolean:
                jsonBuilder.Append(property.boolValue.ToString().ToLower());
                break;
            case SerializedPropertyType.Float:
                jsonBuilder.Append(property.floatValue);
                break;
            case SerializedPropertyType.String:
                jsonBuilder.Append($"\"{EscapeString(property.stringValue)}\"");
                break;
            case SerializedPropertyType.Color:
                jsonBuilder.Append(SerializeColor(property.colorValue));
                break;
            case SerializedPropertyType.Vector2:
                jsonBuilder.Append(SerializeVector2(property.vector2Value));
                break;
            case SerializedPropertyType.Vector3:
                jsonBuilder.Append(SerializeVector3(property.vector3Value));
                break;
            case SerializedPropertyType.Vector4:
                jsonBuilder.Append(SerializeVector4(property.vector4Value));
                break;
            case SerializedPropertyType.ObjectReference:
                if (property.objectReferenceValue != null)
                {
                    // Corrected escaping for literal curly braces
                    jsonBuilder.Append($"{{ \"name\": \"{EscapeString(property.objectReferenceValue.name)}\", \"instanceID\": {property.objectReferenceValue.GetInstanceID()}, \"type\": \"{EscapeString(property.objectReferenceValue.GetType().Name)}\" }}"); // Escape name and type
                }
                else
                {
                    jsonBuilder.Append("null");
                }
                break;
            case SerializedPropertyType.Enum:
                jsonBuilder.Append($"\"{EscapeString(property.enumDisplayNames[property.enumValueIndex])}\""); // Escape enum name
                break;
            case SerializedPropertyType.Generic:
                if (property.isArray)
                {
                    SerializeArray(property, jsonBuilder, indentLevel);
                }
                else
                {
                    // Handle other generic types if needed, for now represent as empty object
                    // Corrected escaping for literal curly braces
                    jsonBuilder.Append("{{}}");
                }
                break;
            // Add more cases for other SerializedPropertyType values as needed
            default:
                jsonBuilder.Append($"\"Unknown type: {property.propertyType}\"");
                break;
        }
    }

    private string SerializeVector2(Vector2 vector)
    {
        // Corrected escaping for literal curly braces
        return $"{{ \"x\": {vector.x}, \"y\": {vector.y} }}";
    }

    private string SerializeVector3(Vector3 vector)
    {
        // Corrected escaping for literal curly braces
        return $"{{ \"x\": {vector.x}, \"y\": {vector.y}, \"z\": {vector.z} }}";
    }

    private string SerializeVector4(Vector4 vector)
    {
        // Corrected escaping for literal curly braces
        return $"{{ \"x\": {vector.x}, \"y\": {vector.y}, \"z\": {vector.z}, \"w\": {vector.w} }}";
    }

    private string SerializeQuaternion(Quaternion quaternion)
    {
        // Represent quaternion as a Vector4 for JSON
        // Corrected escaping for literal curly braces
        return $"{{ \"x\": {quaternion.x}, \"y\": {quaternion.y}, \"z\": {quaternion.z}, \"w\": {quaternion.w} }}";
    }

    private string SerializeColor(Color color)
    {
        // Corrected escaping for literal curly braces
        return $"{{ \"r\": {color.r}, \"g\": {color.g}, \"b\": {color.b}, \"a\": {color.a} }}";
    }

    private string EscapeString(string text)
    {
        if (string.IsNullOrEmpty(text))
            return "";

        return text
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"")
            .Replace("\n", "\\n")
            .Replace("\r", "\\r")
            .Replace("\t", "\\t")
            .Replace("\b", "\\b")
            .Replace("\f", "\\f");
    }

    private string GetIndent(int level)
    {
        if (!prettyPrint) return "";
        return new string(' ', level * indentSize);
    }

    private void WriteToFile(string jsonContent)
    {
        try
        {
            string fullPath = exportPath;
            // If the path is not absolute, assume it's relative to the project root
            if (!Path.IsPathRooted(exportPath))
            {
                fullPath = Path.Combine(Application.dataPath, "..", exportPath);
            }

            // Ensure the directory exists
            string directory = Path.GetDirectoryName(fullPath);
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(fullPath, jsonContent);
            AssetDatabase.Refresh();

            string message = $"Scene exported successfully to {fullPath}";
            Debug.Log(message);
            EditorUtility.DisplayDialog("Export Complete", message, "OK");

            if (logToConsole)
            {
                Debug.Log(jsonContent);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Error writing to file: {e.Message}");
            EditorUtility.DisplayDialog("Export Error", $"Error writing to file: {e.Message}", "OK");
        }
    }
}
