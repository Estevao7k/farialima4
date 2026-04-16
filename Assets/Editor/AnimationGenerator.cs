using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using System.Linq;

public class AnimationGenerator
{
    [MenuItem("Tools/Gerar Animações (Agachar e Pular)")]
    static void Generate()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Animations"))
            AssetDatabase.CreateFolder("Assets", "Animations");

        var crouchClip = CreateCrouchClip();
        var jumpClip = CreateJumpClip();

        SetupAnimatorController(crouchClip, jumpClip);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("Animações criadas e Animator configurado com sucesso!");
    }

    static AnimationClip CreateCrouchClip()
    {
        string path = "Assets/Animations/Crouch_Idle.anim";

        // Se já existe, reutiliza para não perder referências
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing != null)
            AssetDatabase.DeleteAsset(path);

        var clip = new AnimationClip();
        clip.name = "Crouch_Idle";

        // Pose de agachado — flexiona joelhos e inclina tronco levemente
        SetMuscle(clip, "Left Upper Leg Front-Back", 0.55f);
        SetMuscle(clip, "Right Upper Leg Front-Back", 0.55f);
        SetMuscle(clip, "Left Lower Leg Stretch", 0.55f);
        SetMuscle(clip, "Right Lower Leg Stretch", 0.55f);
        SetMuscle(clip, "Spine Front-Back", 0.15f);
        SetMuscle(clip, "Chest Front-Back", 0.1f);
        SetMuscle(clip, "Left Arm Down-Up", -0.1f);
        SetMuscle(clip, "Right Arm Down-Up", -0.1f);
        SetMuscle(clip, "Left Forearm Stretch", 0.2f);
        SetMuscle(clip, "Right Forearm Stretch", 0.2f);

        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        settings.keepOriginalPositionY = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    static AnimationClip CreateJumpClip()
    {
        string path = "Assets/Animations/Jump.anim";

        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing != null)
            AssetDatabase.DeleteAsset(path);

        var clip = new AnimationClip();
        clip.name = "Jump";

        float d = 0.5f; // duração total

        // Pernas encolhem no início e esticam no fim
        SetMuscleKeyframes(clip, "Left Upper Leg Front-Back",
            K(0f, 0f), K(0.1f, 0.35f), K(d * 0.5f, 0.2f), K(d, 0f));
        SetMuscleKeyframes(clip, "Right Upper Leg Front-Back",
            K(0f, 0f), K(0.1f, 0.35f), K(d * 0.5f, 0.2f), K(d, 0f));
        SetMuscleKeyframes(clip, "Left Lower Leg Stretch",
            K(0f, 0f), K(0.1f, 0.4f), K(d * 0.5f, 0.15f), K(d, 0f));
        SetMuscleKeyframes(clip, "Right Lower Leg Stretch",
            K(0f, 0f), K(0.1f, 0.4f), K(d * 0.5f, 0.15f), K(d, 0f));

        // Braços sobem levemente
        SetMuscleKeyframes(clip, "Left Arm Down-Up",
            K(0f, 0f), K(0.1f, 0.35f), K(d * 0.6f, 0.25f), K(d, 0f));
        SetMuscleKeyframes(clip, "Right Arm Down-Up",
            K(0f, 0f), K(0.1f, 0.35f), K(d * 0.6f, 0.25f), K(d, 0f));

        // Tronco leve inclinação
        SetMuscleKeyframes(clip, "Spine Front-Back",
            K(0f, 0f), K(0.1f, -0.1f), K(d, 0f));

        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        settings.keepOriginalPositionY = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    static void SetupAnimatorController(AnimationClip crouchClip, AnimationClip jumpClip)
    {
        string controllerPath = "Assets/Estagiario_Animator.controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (controller == null)
        {
            Debug.LogError("Animator Controller não encontrado em: " + controllerPath);
            return;
        }

        // Adiciona parâmetros se não existirem
        if (!controller.parameters.Any(p => p.name == "isCrouching"))
            controller.AddParameter("isCrouching", AnimatorControllerParameterType.Bool);
        if (!controller.parameters.Any(p => p.name == "jump"))
            controller.AddParameter("jump", AnimatorControllerParameterType.Trigger);

        var sm = controller.layers[0].stateMachine;

        // Encontra estados existentes
        AnimatorState idleState = null, walkState = null;
        AnimatorState crouchState = null, jumpState = null;

        foreach (var child in sm.states)
        {
            if (child.state.name == "Orc Idle") idleState = child.state;
            if (child.state.name == "Orc Walk") walkState = child.state;
            if (child.state.name == "Crouch") crouchState = child.state;
            if (child.state.name == "Jump") jumpState = child.state;
        }

        if (idleState == null || walkState == null)
        {
            Debug.LogError("Estados 'Orc Idle' ou 'Orc Walk' não encontrados no Animator!");
            return;
        }

        // Cria estado Crouch (se não existe)
        if (crouchState == null)
            crouchState = sm.AddState("Crouch", new Vector3(420, 340, 0));
        crouchState.motion = crouchClip;

        // Cria estado Jump (se não existe)
        if (jumpState == null)
            jumpState = sm.AddState("Jump", new Vector3(420, 60, 0));
        jumpState.motion = jumpClip;

        // --- Transições ---

        // Idle → Crouch: isCrouching = true
        AddTransition(idleState, crouchState,
            new Condition("isCrouching", AnimatorConditionMode.If));

        // Walk → Crouch: isCrouching = true
        AddTransition(walkState, crouchState,
            new Condition("isCrouching", AnimatorConditionMode.If));

        // Crouch → Idle: isCrouching = false, isWalking = false
        AddTransition(crouchState, idleState,
            new Condition("isCrouching", AnimatorConditionMode.IfNot),
            new Condition("isWalking", AnimatorConditionMode.IfNot));

        // Crouch → Walk: isCrouching = false, isWalking = true
        AddTransition(crouchState, walkState,
            new Condition("isCrouching", AnimatorConditionMode.IfNot),
            new Condition("isWalking", AnimatorConditionMode.If));

        // Any State → Jump: trigger jump
        bool hasJumpAny = sm.anyStateTransitions.Any(t => t.destinationState == jumpState);
        if (!hasJumpAny)
        {
            var t = sm.AddAnyStateTransition(jumpState);
            t.hasExitTime = false;
            t.duration = 0.1f;
            t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.If, 0, "jump");
        }

        // Jump → Idle: sai quando a animação termina
        AddTransitionWithExitTime(jumpState, idleState, 0.85f);

        EditorUtility.SetDirty(controller);
    }

    // --- Helpers ---

    struct Condition
    {
        public string param;
        public AnimatorConditionMode mode;
        public Condition(string p, AnimatorConditionMode m) { param = p; mode = m; }
    }

    static void AddTransition(AnimatorState from, AnimatorState to, params Condition[] conditions)
    {
        // Evita duplicar transições com mesmo destino
        bool exists = from.transitions.Any(t => t.destinationState == to);
        if (exists) return;

        var transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.duration = 0.15f;
        foreach (var c in conditions)
            transition.AddCondition(c.mode, 0, c.param);
    }

    static void AddTransitionWithExitTime(AnimatorState from, AnimatorState to, float exitTime)
    {
        bool exists = from.transitions.Any(t => t.destinationState == to);
        if (exists) return;

        var transition = from.AddTransition(to);
        transition.hasExitTime = true;
        transition.exitTime = exitTime;
        transition.duration = 0.15f;
    }

    static Keyframe K(float time, float value)
    {
        return new Keyframe(time, value);
    }

    static void SetMuscle(AnimationClip clip, string muscleName, float value)
    {
        var binding = new EditorCurveBinding
        {
            path = "",
            type = typeof(Animator),
            propertyName = muscleName
        };
        AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0f, 1f / 30f, value));
    }

    static void SetMuscleKeyframes(AnimationClip clip, string muscleName, params Keyframe[] keys)
    {
        var binding = new EditorCurveBinding
        {
            path = "",
            type = typeof(Animator),
            propertyName = muscleName
        };
        AnimationUtility.SetEditorCurve(clip, binding, new AnimationCurve(keys));
    }
}
