using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class PlayerCharacterSetupTool
{
    private const string ModelFolder = "Assets/Models";
    private const string AnimationFolder = "Assets/Animations/Player";
    private const string MaskPath = AnimationFolder + "/UpperBodyMask.mask";
    private const string MaterialsFolder = "Assets/Materials/PlayerCharacter";
    private const string ControllerPath = AnimationFolder + "/PlayerAnimator.controller";
    private const string CharacterName = "Ranger";

    [MenuItem("Tools/NPC/Setup Player Character & Animator")]
    private static void SetupPlayerCharacterAndAnimator()
    {
        try
        {
            string modelPath = FindCharacterModel();
            AvatarMask upperBodyMask = AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskPath);
            if (upperBodyMask == null)
            {
                throw new InvalidOperationException("The existing upper-body mask was not found at " + MaskPath);
            }

            AnimationClip idle = LoadAnimationClip("Idle");
            AnimationClip walk = LoadAnimationClip("Walk");
            AnimationClip run = LoadAnimationClip("Run");
            AnimationClip jump = LoadAnimationClip("Jump");
            AnimationClip doubleJump = LoadAnimationClip("DoubleJump");
            AnimationClip spawnCrate = LoadAnimationClip("SpawnCrate");

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null
                && !EditorUtility.DisplayDialog(
                    "Replace Animator Controller?",
                    "This will replace the existing controller at " + ControllerPath + ".",
                    "Replace",
                    "Cancel"))
            {
                return;
            }

            RemapCharacterMaterials(modelPath);
            CreateAnimatorController(upperBodyMask, idle, walk, run, jump, doubleJump, spawnCrate);

            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog(
                "Player character setup",
                "URP character materials and the Generic-rig Animator Controller are ready. " +
                "Replace the Player prefab's placeholder visual with the Ranger model and assign the controller.",
                "OK");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog("Player character setup failed", exception.Message, "OK");
        }
    }

    private static string FindCharacterModel()
    {
        string expectedPath = ModelFolder + "/Player/" + CharacterName + ".fbx";
        if (AssetDatabase.LoadMainAssetAtPath(expectedPath) != null)
        {
            return expectedPath;
        }

        string[] candidates = AssetDatabase.GetAllAssetPaths()
            .Where(path => path.StartsWith(ModelFolder + "/", StringComparison.OrdinalIgnoreCase))
            .Where(path => Path.GetExtension(path).Equals(".fbx", StringComparison.OrdinalIgnoreCase))
            .Distinct()
            .ToArray();

        if (candidates.Length == 1)
        {
            return candidates[0];
        }

        throw new InvalidOperationException(
            "Expected " + expectedPath + " or exactly one FBX under " + ModelFolder + ".");
    }

    private static AnimationClip LoadAnimationClip(string clipFileName)
    {
        string path = AnimationFolder + "/" + clipFileName + ".fbx";
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>()
            .FirstOrDefault(candidate => !candidate.name.StartsWith("__", StringComparison.Ordinal));

        if (clip == null)
        {
            throw new InvalidOperationException("Required animation clip was not found in " + path + ".");
        }

        return clip;
    }

    private static void RemapCharacterMaterials(string modelPath)
    {
        ModelImporter importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if (importer == null)
        {
            throw new InvalidOperationException("Could not load a ModelImporter for " + modelPath + ".");
        }

        if (importer.animationType != ModelImporterAnimationType.Generic)
        {
            throw new InvalidOperationException(
                "The character model must use the Generic rig. Set its Rig > Animation Type to Generic, then rerun this tool.");
        }

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
        {
            throw new InvalidOperationException("The Universal Render Pipeline/Lit shader could not be found.");
        }

        EnsureFolder(MaterialsFolder);
        List<Texture2D> projectTextures = FindCharacterTextures();
        Material[] sourceMaterials = AssetDatabase.LoadAllAssetsAtPath(modelPath)
            .OfType<Material>()
            .ToArray();

        if (sourceMaterials.Length == 0)
        {
            throw new InvalidOperationException(
                "No imported material slots were found in " + modelPath + "; there is nothing to remap.");
        }

        string modelName = Path.GetFileNameWithoutExtension(modelPath);
        foreach (Material sourceMaterial in sourceMaterials)
        {
            Texture2D texture = sourceMaterial.mainTexture as Texture2D;
            if (texture == null)
            {
                texture = FindMatchingTexture(sourceMaterial.name, modelName, projectTextures);
            }

            string materialPath = MaterialsFolder + "/" + MakeAssetFileName(sourceMaterial.name) + ".mat";
            Material urpMaterial = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (urpMaterial == null)
            {
                urpMaterial = new Material(urpLit);
                AssetDatabase.CreateAsset(urpMaterial, materialPath);
            }
            else
            {
                urpMaterial.shader = urpLit;
            }

            urpMaterial.name = Path.GetFileNameWithoutExtension(materialPath);
            if (sourceMaterial.HasProperty("_Color") && urpMaterial.HasProperty("_BaseColor"))
            {
                urpMaterial.SetColor("_BaseColor", sourceMaterial.color);
            }

            if (texture != null)
            {
                urpMaterial.SetTexture("_BaseMap", texture);
            }

            EditorUtility.SetDirty(urpMaterial);
            importer.AddRemap(
                new AssetImporter.SourceAssetIdentifier(typeof(Material), sourceMaterial.name),
                urpMaterial);
        }

        importer.SaveAndReimport();
    }

    private static List<Texture2D> FindCharacterTextures()
    {
        string[] texturePaths = AssetDatabase.FindAssets("t:Texture2D", new[] { ModelFolder, "Assets/Textures" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Distinct()
            .ToArray();

        return texturePaths
            .Where(path =>
            {
                string extension = Path.GetExtension(path);
                return extension.Equals(".png", StringComparison.OrdinalIgnoreCase)
                    || extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                    || extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase);
            })
            .Select(AssetDatabase.LoadAssetAtPath<Texture2D>)
            .Where(texture => texture != null)
            .ToList();
    }

    private static Texture2D FindMatchingTexture(
        string materialName,
        string modelName,
        IReadOnlyList<Texture2D> textures)
    {
        bool materialUsesBow = materialName.IndexOf("bow", StringComparison.OrdinalIgnoreCase) >= 0;
        string[] materialTokens = materialName.Split(
            new[] { '_', ' ', '-', '.', '(', ')' },
            StringSplitOptions.RemoveEmptyEntries);

        return textures
            .Select(texture => new
            {
                Texture = texture,
                Name = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(texture))
            })
            .Select(candidate =>
            {
                bool textureIsBow = candidate.Name.IndexOf("bow", StringComparison.OrdinalIgnoreCase) >= 0;
                int score = candidate.Name.IndexOf(modelName, StringComparison.OrdinalIgnoreCase) >= 0 ? 10 : 0;
                score += materialUsesBow == textureIsBow ? 20 : -20;
                score += materialTokens
                    .Where(token => token.Length > 2)
                    .Count(token => candidate.Name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0) * 3;
                return new { candidate.Texture, Score = score };
            })
            .Where(candidate => candidate.Score > 0)
            .OrderByDescending(candidate => candidate.Score)
            .Select(candidate => candidate.Texture)
            .FirstOrDefault();
    }

    private static string MakeAssetFileName(string sourceName)
    {
        string safeName = string.Join("_", sourceName.Split(Path.GetInvalidFileNameChars()));
        return string.IsNullOrWhiteSpace(safeName) ? "Ranger_Material" : safeName;
    }

    private static void CreateAnimatorController(
        AvatarMask upperBodyMask,
        AnimationClip idle,
        AnimationClip walk,
        AnimationClip run,
        AnimationClip jump,
        AnimationClip doubleJump,
        AnimationClip spawnCrate)
    {
        AnimatorController existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (existing != null)
        {
            if (!AssetDatabase.DeleteAsset(ControllerPath))
            {
                throw new InvalidOperationException("Could not replace the existing controller at " + ControllerPath + ".");
            }
        }

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("DoubleJump", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("SpawnCrate", AnimatorControllerParameterType.Trigger);

        AnimatorControllerLayer[] layers = controller.layers;
        layers[0].name = "Base Layer";
        controller.layers = layers;

        AnimatorStateMachine baseStateMachine = controller.layers[0].stateMachine;
        BlendTree locomotionTree = new BlendTree
        {
            name = "Locomotion",
            blendType = BlendTreeType.Simple1D,
            blendParameter = "Speed",
            useAutomaticThresholds = false
        };
        locomotionTree.AddChild(idle, 0f);
        locomotionTree.AddChild(walk, 5f);
        locomotionTree.AddChild(run, 8f);
        AssetDatabase.AddObjectToAsset(locomotionTree, controller);

        AnimatorState locomotion = baseStateMachine.AddState("Locomotion", new Vector3(250f, 50f, 0f));
        locomotion.motion = locomotionTree;
        AnimatorState jumpState = baseStateMachine.AddState("Jump", new Vector3(500f, 150f, 0f));
        jumpState.motion = jump;
        AnimatorState doubleJumpState = baseStateMachine.AddState("DoubleJump", new Vector3(500f, 300f, 0f));
        doubleJumpState.motion = doubleJump;
        baseStateMachine.defaultState = locomotion;

        AddTriggerTransition(locomotion, jumpState, "Jump");
        AddTriggerTransition(locomotion, doubleJumpState, "DoubleJump");
        AddTriggerTransition(jumpState, doubleJumpState, "DoubleJump");
        AddGroundedTransition(jumpState, locomotion);
        AddGroundedTransition(doubleJumpState, locomotion);

        controller.AddLayer("Upper Body");
        layers = controller.layers;
        layers[1].avatarMask = upperBodyMask;
        layers[1].defaultWeight = 1f;
        layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
        controller.layers = layers;

        AnimatorStateMachine upperBodyStateMachine = controller.layers[1].stateMachine;
        AnimatorState empty = upperBodyStateMachine.AddState("Empty", new Vector3(250f, 100f, 0f));
        AnimatorState crateSpawn = upperBodyStateMachine.AddState("Spawn Crate", new Vector3(500f, 100f, 0f));
        crateSpawn.motion = spawnCrate;
        upperBodyStateMachine.defaultState = empty;

        AddTriggerTransition(empty, crateSpawn, "SpawnCrate");
        AnimatorStateTransition returnToEmpty = crateSpawn.AddTransition(empty);
        returnToEmpty.hasExitTime = true;
        returnToEmpty.exitTime = 0.9f;
        returnToEmpty.duration = 0.05f;

        EditorUtility.SetDirty(controller);
    }

    private static void AddTriggerTransition(AnimatorState from, AnimatorState to, string triggerName)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.duration = 0.05f;
        transition.AddCondition(AnimatorConditionMode.If, 0f, triggerName);
    }

    private static void AddGroundedTransition(AnimatorState from, AnimatorState to)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.duration = 0.05f;
        transition.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string folderName = Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent))
        {
            EnsureFolder(parent);
        }

        AssetDatabase.CreateFolder(parent, folderName);
    }
}
