// File: Assets/Editor/CreateJeepDriveByMuzzleFX.cs
// Creates a prefab: Assets/VFX/JeepDriveByMuzzleFX.prefab with left/right muzzle FX. // New!

using UnityEditor;                                     // New!
using UnityEngine;                                     // New!
using UnityEngine.Rendering;                           // New!

public static class CreateJeepDriveByMuzzleFX          // New!
{
    [MenuItem("Tools/VFX/Create Jeep Drive-By Muzzle FX Prefab")] // New!
    public static void CreatePrefab()                   // New!
    {
        // Root GO
        var root = new GameObject("JeepDriveByMuzzleFX");          // New!
        Undo.RegisterCreatedObjectUndo(root, "Create JeepDriveByMuzzleFX"); // New!
        root.transform.position = Vector3.zero;                     // New!

        // Left/Right placeholders (tweak these x offsets after placing on your Jeep) // New!
        var left = new GameObject("MuzzleLeft");                   // New!
        var right = new GameObject("MuzzleRight");                  // New!
        left.transform.SetParent(root.transform, false);            // New!
        right.transform.SetParent(root.transform, false);           // New!
        left.transform.localPosition = new Vector3(-0.6f, 0f, 0f); // New!
        right.transform.localPosition = new Vector3(0.6f, 0f, 0f); // New!
        left.transform.localRotation = Quaternion.identity;        // New!
        right.transform.localRotation = Quaternion.identity;        // New!

        // Make particle materials (fallback to default if shaders missing)           // New!
        var additiveShader = Shader.Find("Particles/Additive");     // New!
        var alphaShader = Shader.Find("Particles/Standard Unlit"); // New!
        var matFlash = new Material(additiveShader ? additiveShader : Shader.Find("Sprites/Default")); // New!
        matFlash.name = "MAT_MuzzleFlash_Additive";                 // New!
        var matSmoke = new Material(alphaShader ? alphaShader : Shader.Find("Sprites/Default"));       // New!
        matSmoke.name = "MAT_MuzzleSmoke_Alpha";                    // New!
        TryEnsureFolder("Assets/VFX/Materials");                    // New!
        AssetDatabase.CreateAsset(matFlash, "Assets/VFX/Materials/MAT_MuzzleFlash_Additive.mat"); // New!
        AssetDatabase.CreateAsset(matSmoke, "Assets/VFX/Materials/MAT_MuzzleSmoke_Alpha.mat");    // New!

        // Build both sides
        BuildSide(left.transform, matFlash, matSmoke);              // New!
        BuildSide(right.transform, matFlash, matSmoke);             // New!

        // Save prefab
        TryEnsureFolder("Assets/VFX");                              // New!
        string prefabPath = "Assets/VFX/JeepDriveByMuzzleFX.prefab";// New!
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath); // New!
        Object.DestroyImmediate(root);                              // New!
        AssetDatabase.SaveAssets();                                 // New!
        Selection.activeObject = prefab;                            // New!
        EditorUtility.DisplayDialog("Done", "Created " + prefabPath, "OK"); // New!
    }

    private static void BuildSide(Transform parent, Material matFlash, Material matSmoke) // New!
    {
        // === FLASH (main) ========================================================
        var flashGO = new GameObject("Flash_PS");                   // New!
        flashGO.transform.SetParent(parent, false);                 // New!
        var flash = flashGO.AddComponent<ParticleSystem>();         // New!
        var rFlash = flashGO.GetComponent<ParticleSystemRenderer>(); // New!
        rFlash.renderMode = ParticleSystemRenderMode.Billboard;     // New!
        rFlash.material = matFlash;                                 // New!
        rFlash.sortingFudge = 1.5f;                                 // New!

        var main = flash.main;                                      // New!
        main.duration = 0.05f;                                      // New!
        main.loop = false;                                          // New!
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.05f, 0.10f); // New!
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.0f, 0.2f);   // New!
        main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.70f); // New!
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad); // New!
        main.simulationSpace = ParticleSystemSimulationSpace.Local; // New!
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;     // New!

        var emission = flash.emission;                              // New!
        emission.rateOverTime = 0f;                                 // New!
        emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 8, 12) }); // New!

        var shape = flash.shape;                                    // New!
        shape.shapeType = ParticleSystemShapeType.Cone;             // New!
        shape.angle = 14f;                                          // New!
        shape.radius = 0.01f;                                       // New!

        var colLifetime = flash.colorOverLifetime;                  // New!
        colLifetime.enabled = true;                                 // New!
        var grad = new Gradient();                                  // New!
        grad.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(new Color(1f, 0.97f, 0.79f), 0f),
                new GradientColorKey(new Color(1f, 0.60f, 0.24f), 0.35f),
                new GradientColorKey(new Color(1f, 0.15f, 0.10f), 0.6f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.6f, 0.35f),
                new GradientAlphaKey(0.0f, 1f)
            }
        );
        colLifetime.color = new ParticleSystem.MinMaxGradient(grad); // New!

        var sizeLifetime = flash.sizeOverLifetime;                  // New!
        sizeLifetime.enabled = true;                                // New!
        var curve = new AnimationCurve(
            new Keyframe(0f, 0.0f, 3f, 3f),
            new Keyframe(0.1f, 1.0f, 0f, 0f),
            new Keyframe(1f, 0.0f, 0f, 0f)
        );
        sizeLifetime.size = new ParticleSystem.MinMaxCurve(1f, curve); // New!

        // === SPARKS ==============================================================
        var sparksGO = new GameObject("Sparks_PS");                 // New!
        sparksGO.transform.SetParent(parent, false);                // New!
        var sparks = sparksGO.AddComponent<ParticleSystem>();       // New!
        var rSparks = sparksGO.GetComponent<ParticleSystemRenderer>(); // New!
        rSparks.renderMode = ParticleSystemRenderMode.Stretch;      // New!
        rSparks.velocityScale = 0f;                                 // New!
        rSparks.lengthScale = 2f;                                   // New!
        rSparks.material = matFlash;                                // New!

        var sMain = sparks.main;                                    // New!
        sMain.loop = false;                                         // New!
        sMain.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.16f); // New!
        sMain.startSpeed = new ParticleSystem.MinMaxCurve(7f, 10f);      // New!
        sMain.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f); // New!
        sMain.gravityModifier = 0.4f;                               // New!

        var sEmission = sparks.emission;                            // New!
        sEmission.rateOverTime = 0f;                                // New!
        sEmission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 3, 6) }); // New!

        var sShape = sparks.shape;                                  // New!
        sShape.shapeType = ParticleSystemShapeType.Cone;            // New!
        sShape.angle = 6f;                                          // New!
        sShape.radius = 0.005f;                                     // New!

        var sColor = sparks.colorOverLifetime;                      // New!
        sColor.enabled = true;                                      // New!
        var gradS = new Gradient();                                 // New!
        gradS.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(new Color(1f, 0.91f, 0.67f), 0f),
                new GradientColorKey(new Color(1f, 0.65f, 0.26f), 0.6f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        sColor.color = new ParticleSystem.MinMaxGradient(gradS);    // New!

        // === SMOKE ===============================================================
        var smokeGO = new GameObject("Smoke_PS");                   // New!
        smokeGO.transform.SetParent(parent, false);                 // New!
        var smoke = smokeGO.AddComponent<ParticleSystem>();         // New!
        var rSmoke = smokeGO.GetComponent<ParticleSystemRenderer>(); // New!
        rSmoke.renderMode = ParticleSystemRenderMode.Billboard;     // New!
        rSmoke.material = matSmoke;                                 // New!

        var mMain = smoke.main;                                     // New!
        mMain.loop = false;                                         // New!
        mMain.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.40f); // New!
        mMain.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);   // New!
        mMain.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f); // New!
        mMain.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.35f)); // New!

        var mEmission = smoke.emission;                             // New!
        mEmission.rateOverTime = 0f;                                // New!
        mEmission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 4, 6) }); // New!

        var mShape = smoke.shape;                                   // New!
        mShape.shapeType = ParticleSystemShapeType.Cone;            // New!
        mShape.angle = 18f;                                         // New!
        mShape.radius = 0.01f;                                      // New!

        var mColor = smoke.colorOverLifetime;                       // New!
        mColor.enabled = true;                                      // New!
        var gradM = new Gradient();                                 // New!
        gradM.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(new Color(0.63f,0.63f,0.63f), 0f),
                new GradientColorKey(new Color(0.50f,0.50f,0.50f), 0.7f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0.35f, 0f),
                new GradientAlphaKey(0.0f,  1f)
            }
        );
        mColor.color = new ParticleSystem.MinMaxGradient(gradM);    // New!

        var mSize = smoke.sizeOverLifetime;                         // New!
        mSize.enabled = true;                                       // New!
        var smokeCurve = new AnimationCurve(
            new Keyframe(0f, 0.6f),
            new Keyframe(0.6f, 1.0f),
            new Keyframe(1f, 0.0f)
        );
        mSize.size = new ParticleSystem.MinMaxCurve(1f, smokeCurve);// New!

        // OPTIONAL: wire as sub-emitters (so you can just Play() the Flash and get sparks+smoke) // New!
        var subs = flash.subEmitters;                               // New!
        subs.enabled = true;                                        // New!
        subs.AddSubEmitter(sparks, ParticleSystemSubEmitterType.Birth, ParticleSystemSubEmitterProperties.InheritNothing); // New!
        subs.AddSubEmitter(smoke, ParticleSystemSubEmitterType.Birth, ParticleSystemSubEmitterProperties.InheritNothing); // New!
    }

    private static void TryEnsureFolder(string path)                // New!
    {
        var parts = path.Split('/');                                // New!
        string curr = parts[0];                                      // New!
        for (int i = 1; i < parts.Length; i++)
        {
            string next = curr + "/" + parts[i];                    // New!
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(curr, parts[i]);         // New!
            curr = next;                                            // New!
        }
    }
}
