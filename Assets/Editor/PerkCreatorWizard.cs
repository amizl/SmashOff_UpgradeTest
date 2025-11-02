// PerkCreatorWizard.cs  – generates scripts compatible with your PerkLogic
#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public class PerkCreatorWizard : EditorWindow
{
    // ───────── GUI state
    private string displayName = "New Perk";
    private Sprite icon;
    private bool soldier;
    private bool jeep;
    private bool tank;

    // ───────── Paths (edit as needed)
    private const string scriptsRoot = "Assets/_Scripts/Perks";
    private const string prefabRoot = "Assets/Resources/Perks";
    private const string registryCS = "Assets/_Scripts/Perks/PerkRegistry.cs";
    private const string weeklyMgrCS = "Assets/_Scripts/Perks/Shop/WeeklyPerkManager.cs";

    [MenuItem("Tools/Perk Creator Wizard")]
    public static void ShowWindow() => GetWindow<PerkCreatorWizard>("Perk Creator");

    // ───────── GUI
    private void OnGUI()
    {
        GUILayout.Label("Create a New Perk", EditorStyles.boldLabel);

        displayName = EditorGUILayout.TextField("Perk Name", displayName);
        icon = (Sprite)EditorGUILayout.ObjectField("Icon (sprite)", icon, typeof(Sprite), false);

        GUILayout.Space(4);
        GUILayout.Label("Allowed Unit Types");
        soldier = EditorGUILayout.ToggleLeft("Soldier", soldier);
        jeep = EditorGUILayout.ToggleLeft("Jeep", jeep);
        tank = EditorGUILayout.ToggleLeft("Tank", tank);

        GUILayout.Space(8);
        if (GUILayout.Button("CREATE PERK", GUILayout.Height(28)))
        {
            if (!soldier && !jeep && !tank)
            {
                EditorUtility.DisplayDialog("No Unit Type Selected",
                    "Select at least one unit type.", "OK");
                return;
            }
            CreateEverything();
        }
    }

    // ───────── Core
    private void CreateEverything()
    {
        // names & paths
        string safeId = displayName.Replace(" ", "").Replace("-", "").ToLower();
        string className = "Perk_" + displayName.Replace(" ", "");
        string unitFolder = soldier ? "Soldier" : jeep ? "Jeep" : "Tank";

        string scriptFolder = $"{scriptsRoot}/{unitFolder}/{className.Replace("Perk_", "")}";
        string scriptPath = $"{scriptFolder}/{className}.cs";
        string prefabPath = $"{prefabRoot}/{safeId}.prefab";

        Directory.CreateDirectory(scriptFolder);
        Directory.CreateDirectory(prefabRoot);

        // generate script
        if (!File.Exists(scriptPath))
        {
            File.WriteAllText(scriptPath, GenerateScript(className, safeId));
            Debug.Log($"[PerkWizard] Script generated → {scriptPath}");
        }

        // create prefab with PerkDefinition
        GameObject go = new(displayName);
        var def = go.AddComponent<PerkDefinition>();
        def.perkId = safeId;
        def.displayName = displayName;
        def.icon = icon;
        def.applicableUnits.Clear();
        if (soldier) def.applicableUnits.Add("Soldier");
        if (jeep) def.applicableUnits.Add("Jeep");
        if (tank) def.applicableUnits.Add("Tank");

        PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        GameObject.DestroyImmediate(go);

        InsertIntoWeeklyManager(safeId);
        InsertIntoRegistry(safeId, className);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[PerkWizard] COMPLETE – Prefab, script, registry & weekly list created for '{safeId}'");
    }

    // ───────── Helpers
    private static string GenerateScript(string className, string perkId)
    {
        var sb = new StringBuilder();
        sb.AppendLine("using UnityEngine;");
        sb.AppendLine();
        sb.AppendLine($"public class {className} : PerkLogic");
        sb.AppendLine("{");
        sb.AppendLine("    private void Awake()");
        sb.AppendLine("    {");
        sb.AppendLine($"   //     perkId = \"{perkId}\";   // must match prefab name");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine("    public void TryTrigger()");
        sb.AppendLine("    {");
        sb.AppendLine("        // TODO: add perk behaviour here");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static void InsertIntoWeeklyManager(string id)
    {
        if (!File.Exists(weeklyMgrCS)) return;

        var lines = File.ReadAllLines(weeklyMgrCS);

        for (int i = 0; i < lines.Length; i++)
        {
            // Look for the line that starts the "all" list
            if (lines[i].Contains("var all = new List<string"))
            {
                // Skip if the id is already present
                if (lines[i].Contains($"\"{id}\""))
                    return;

                // Insert before the closing brace of the list literal
                int brace = lines[i].LastIndexOf('}');
                if (brace != -1)
                {
                    lines[i] = lines[i].Insert(brace, $" , \"{id}\"");
                    File.WriteAllLines(weeklyMgrCS, lines);
                    Debug.Log($"[PerkWizard] Added '{id}' to WeeklyPerkManager list");
                }
                return;
            }
        }
    }
    private static void InsertIntoRegistry(string id, string className)
    {
        if (!File.Exists(registryCS)) return;
        var text = File.ReadAllText(registryCS);
        if (text.Contains($"\"{id}\"")) return;
        int idx = text.LastIndexOf("};");
        if (idx == -1) return;
        text = text.Insert(idx, $"        {{ \"{id}\", typeof({className}) }}, // New!\n");
        File.WriteAllText(registryCS, text);
    }
}
#endif
