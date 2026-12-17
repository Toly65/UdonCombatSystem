using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;

#if UNITY_EDITOR
[CustomEditor(typeof(UCS_ArcadeGun), true)]
public class UCS_ArcadeGunEditor : Editor
{
    // Every arcade gun animates through an AnimatorOverrideController of this template, so
    // setting up a gun is just filling four clip slots. The state machine never needs editing.
    public const string TemplatePath = "Packages/com.toly65.udon-combat-system/Runtime/Guns/Arcade/UCS_ArcadeTemplate.controller";

    // template placeholder clip name, slot label, tooltip, state names to borrow a clip from when converting a controller
    private static readonly string[] SlotClips = { "Arcade Idle", "Arcade Fire", "Arcade Fire Empty", "Arcade Reload", "Arcade Reload Left" };
    private static readonly string[] SlotLabels = { "Idle", "Fire", "Fire Empty", "Reload", "Reload (Left Hand)" };
    private const int ReloadSlot = 3;
    private const int ReloadLeftSlot = 4;
    private static readonly string[] SlotTips =
    {
        "Rest pose: slide / bolt forward. One frame is enough.",
        "One shot: slide / bolt goes back and returns. Keep it shorter than the time between shots.",
        "Last round: slide / bolt goes back and stays back until the reload finishes.",
        "Optional. Plays once per reload when the gun is in the right hand (and on desktop), stretched or squeezed to fit Reload Time.",
        "Optional. Played instead of Reload when a VR player holds the gun in the left hand. Empty = use the Reload clip. Must be the same length as Reload."
    };
    private static readonly string[][] SlotStateNames =
    {
        new[] { "Idle", "FireIdle", "SlideForward" },
        new[] { "Fire", "FireCycle" },
        new[] { "Fire Empty", "FireEmpty", "FireCycleLock", "FireLock" },
        new[] { "Reload" },
        new[] { "Reload Left" }
    };

    private Editor baseEditor;
    private SerializedProperty gunPickupProp;
    private SerializedProperty desktopReloadKeyEnabledProp;
    private SerializedProperty desktopReloadKeyProp;
    private SerializedProperty vrReloadGestureProp;
    private SerializedProperty gestureReferenceProp;
    private SerializedProperty gestureAngleProp;
    private SerializedProperty gestureHoldTimeProp;
    private SerializedProperty reloadClipLengthProp;
    private SerializedProperty reloadTimeProp;
    private SerializedProperty gunAnimatorProp;

    void OnEnable()
    {
        baseEditor = CreateEditor(target, typeof(UCS_BaseGunEditor));
        gunPickupProp = serializedObject.FindProperty("gunPickup");
        desktopReloadKeyEnabledProp = serializedObject.FindProperty("desktopReloadKeyEnabled");
        desktopReloadKeyProp = serializedObject.FindProperty("desktopReloadKey");
        vrReloadGestureProp = serializedObject.FindProperty("vrReloadGesture");
        gestureReferenceProp = serializedObject.FindProperty("gestureReference");
        gestureAngleProp = serializedObject.FindProperty("gestureAngle");
        gestureHoldTimeProp = serializedObject.FindProperty("gestureHoldTime");
        reloadClipLengthProp = serializedObject.FindProperty("reloadClipLength");
        reloadTimeProp = serializedObject.FindProperty("ReloadTime");
        gunAnimatorProp = serializedObject.FindProperty("GunAnimator");
    }

    void OnDisable()
    {
        if (baseEditor != null)
        {
            DestroyImmediate(baseEditor);
        }
    }

    public override void OnInspectorGUI()
    {
        if (baseEditor != null)
        {
            baseEditor.OnInspectorGUI();
        }

        serializedObject.Update();
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Arcade Reload", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Auto Reload (Gun Settings) reloads by itself when empty, for desktop and VR.", MessageType.None);
        EditorGUILayout.PropertyField(gunPickupProp, new GUIContent("Gun Pickup", "The pickup that holds this gun (Primary Grip)."));

        EditorGUILayout.PropertyField(desktopReloadKeyEnabledProp, new GUIContent("Desktop Reload Key"));
        EditorGUI.BeginDisabledGroup(!desktopReloadKeyEnabledProp.boolValue);
        EditorGUI.indentLevel++;
        EditorGUILayout.PropertyField(desktopReloadKeyProp, new GUIContent("Key"));
        EditorGUI.indentLevel--;
        EditorGUI.EndDisabledGroup();

        EditorGUILayout.PropertyField(vrReloadGestureProp, new GUIContent("VR Reload Gesture", "Point the barrel down and/or up to reload."));
        EditorGUI.BeginDisabledGroup(vrReloadGestureProp.enumValueIndex == (int)UCS_ArcadeReloadGesture.None);
        EditorGUI.indentLevel++;
        EditorGUILayout.PropertyField(gestureReferenceProp, new GUIContent("Gesture Reference", "Forward axis = barrel direction. Usually the MuzzlePoint."));
        EditorGUILayout.PropertyField(gestureAngleProp, new GUIContent("Gesture Angle"));
        EditorGUILayout.PropertyField(gestureHoldTimeProp, new GUIContent("Gesture Hold Time"));
        EditorGUI.indentLevel--;
        EditorGUI.EndDisabledGroup();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Arcade Animations", EditorStyles.boldLabel);
        DrawAnimationSlots();

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawAnimationSlots()
    {
        Animator animator = gunAnimatorProp.objectReferenceValue as Animator;
        if (animator == null)
        {
            EditorGUILayout.HelpBox("Assign Gun Animator (Animation Settings) first: the Animator on the gun's mesh root.", MessageType.Warning);
            return;
        }

        AnimatorController template = AssetDatabase.LoadAssetAtPath<AnimatorController>(TemplatePath);
        if (template == null)
        {
            EditorGUILayout.HelpBox("Arcade template controller not found at " + TemplatePath, MessageType.Error);
            return;
        }

        AnimatorOverrideController overrides = animator.runtimeAnimatorController as AnimatorOverrideController;
        if (overrides == null || overrides.runtimeAnimatorController != template)
        {
            string current = animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.name : "none";
            EditorGUILayout.HelpBox("This gun's Animator (" + current + ") is not an arcade animator.\nCreate one, then drop your Idle, Fire, Fire Empty and Reload clips into the slots that appear here. Clips are borrowed from the current controller where the state names match.", MessageType.Info);
            if (GUILayout.Button("Create Arcade Animator"))
            {
                CreateArcadeAnimator(animator, template);
            }
            return;
        }

        EditorGUI.BeginDisabledGroup(true);
        EditorGUILayout.ObjectField(new GUIContent("Animator Asset", "Override of the arcade template. Several guns may share one."), overrides, typeof(AnimatorOverrideController), false);
        EditorGUI.EndDisabledGroup();

        AnimationClip reloadPlaceholder = FindTemplateClip(template, SlotClips[ReloadSlot]);
        AnimationClip leftPlaceholder = FindTemplateClip(template, SlotClips[ReloadLeftSlot]);
        AnimationClip reloadClip = reloadPlaceholder != null ? overrides[reloadPlaceholder] : null;
        if (reloadClip == reloadPlaceholder) reloadClip = null;

        // an unset left-hand slot must play the right-hand clip, not the empty placeholder
        if (leftPlaceholder != null && reloadClip != null && overrides[leftPlaceholder] == leftPlaceholder)
        {
            overrides[leftPlaceholder] = reloadClip;
            EditorUtility.SetDirty(overrides);
            AssetDatabase.SaveAssetIfDirty(overrides);
        }

        for (int i = 0; i < SlotClips.Length; i++)
        {
            AnimationClip placeholder = FindTemplateClip(template, SlotClips[i]);
            if (placeholder == null) continue;

            AnimationClip assigned = overrides[placeholder];
            // the left slot falls back to the right-hand clip, which reads as "empty" here
            if (assigned == placeholder || (i == ReloadLeftSlot && assigned == reloadClip)) assigned = null;

            EditorGUI.BeginChangeCheck();
            AnimationClip picked = (AnimationClip)EditorGUILayout.ObjectField(new GUIContent(SlotLabels[i], SlotTips[i]), assigned, typeof(AnimationClip), false);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(overrides, "Set Arcade Animation");
                if (i == ReloadLeftSlot)
                {
                    overrides[placeholder] = picked != null ? picked : reloadClip;
                }
                else
                {
                    overrides[placeholder] = picked;
                    if (i == ReloadSlot)
                    {
                        // keep an unset left slot following the right-hand clip
                        AnimationClip left = leftPlaceholder != null ? overrides[leftPlaceholder] : null;
                        if (leftPlaceholder != null && (left == leftPlaceholder || left == reloadClip)) overrides[leftPlaceholder] = picked;
                        reloadClip = picked;
                    }
                }
                EditorUtility.SetDirty(overrides);
                AssetDatabase.SaveAssetIfDirty(overrides);
            }

            if (i == ReloadLeftSlot && reloadClip != null && assigned == null)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(" ", "Uses the Reload clip", EditorStyles.miniLabel);
                if (GUILayout.Button(new GUIContent("Create Mirrored", "Saves a left-hand copy of the Reload clip, mirrored across the gun's centre line, and assigns it."), EditorStyles.miniButton, GUILayout.Width(110)))
                {
                    AnimationClip mirrored = CreateMirroredClip(reloadClip);
                    if (mirrored != null)
                    {
                        Undo.RecordObject(overrides, "Set Arcade Animation");
                        overrides[leftPlaceholder] = mirrored;
                        EditorUtility.SetDirty(overrides);
                        AssetDatabase.SaveAssetIfDirty(overrides);
                    }
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        // keep the runtime's copy of the reload clip length in step with the slot
        float length = reloadClip != null ? reloadClip.length : 0f;
        if (!Mathf.Approximately(reloadClipLengthProp.floatValue, length))
        {
            reloadClipLengthProp.floatValue = length;
        }

        if (reloadClip != null)
        {
            float reloadTime = reloadTimeProp.floatValue;
            float speed = reloadTime > 0f ? length / reloadTime : 1f;
            EditorGUILayout.HelpBox(string.Format("Reload clip is {0:0.##} s and plays at x{1:0.##} to fill Reload Time ({2:0.##} s).", length, speed, reloadTime), MessageType.None);
        }
        else
        {
            EditorGUILayout.HelpBox("No reload clip: the gun reloads without an animation.", MessageType.None);
        }
    }

    // Mirrors a generic transform clip across each animated object's parent YZ plane (the gun's
    // centre line when the gun is built facing +Z): position X and rotation Y/Z flip sign.
    // Parts that sit off-centre and move sideways (a side-mounted lever) may need touching up.
    public static AnimationClip CreateMirroredClip(AnimationClip source)
    {
        string sourcePath = AssetDatabase.GetAssetPath(source);
        string folder = string.IsNullOrEmpty(sourcePath) ? "Assets" : System.IO.Path.GetDirectoryName(sourcePath).Replace('\\', '/');
        string path = EditorUtility.SaveFilePanelInProject("Save Mirrored Reload", source.name + " Left", "anim", "Where to save the left-hand reload clip", folder);
        if (string.IsNullOrEmpty(path)) return null;

        AnimationClip mirrored = BuildMirroredClip(source);
        AssetDatabase.CreateAsset(mirrored, path);
        AssetDatabase.SaveAssets();
        return mirrored;
    }

    public static AnimationClip BuildMirroredClip(AnimationClip source)
    {
        AnimationClip mirrored = new AnimationClip();
        mirrored.frameRate = source.frameRate;
        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(source))
        {
            AnimationCurve curve = AnimationUtility.GetEditorCurve(source, binding);
            if (binding.type == typeof(Transform) && IsMirroredProperty(binding.propertyName))
            {
                Keyframe[] keys = curve.keys;
                for (int k = 0; k < keys.Length; k++)
                {
                    keys[k].value = -keys[k].value;
                    keys[k].inTangent = -keys[k].inTangent;
                    keys[k].outTangent = -keys[k].outTangent;
                }
                curve.keys = keys;
            }
            AnimationUtility.SetEditorCurve(mirrored, binding, curve);
        }
        foreach (EditorCurveBinding binding in AnimationUtility.GetObjectReferenceCurveBindings(source))
        {
            AnimationUtility.SetObjectReferenceCurve(mirrored, binding, AnimationUtility.GetObjectReferenceCurve(source, binding));
        }
        AnimationUtility.SetAnimationEvents(mirrored, AnimationUtility.GetAnimationEvents(source));
        return mirrored;
    }

    private static bool IsMirroredProperty(string property)
    {
        return property == "m_LocalPosition.x"
            || property == "localEulerAnglesRaw.y" || property == "localEulerAnglesRaw.z"
            || property == "m_LocalRotation.y" || property == "m_LocalRotation.z";
    }

    private static AnimationClip FindTemplateClip(AnimatorController template, string clipName)
    {
        foreach (AnimationClip clip in template.animationClips)
        {
            if (clip != null && clip.name == clipName) return clip;
        }
        return null;
    }

    private static void CreateArcadeAnimator(Animator animator, AnimatorController template)
    {
        RuntimeAnimatorController previous = animator.runtimeAnimatorController;
        string folder = "Assets";
        string previousPath = previous != null ? AssetDatabase.GetAssetPath(previous) : "";
        if (!string.IsNullOrEmpty(previousPath)) folder = System.IO.Path.GetDirectoryName(previousPath).Replace('\\', '/');

        string gunName = animator.GetComponentInParent<UCS_ArcadeGun>() != null ? animator.GetComponentInParent<UCS_ArcadeGun>().gameObject.name : animator.gameObject.name;
        string path = EditorUtility.SaveFilePanelInProject("Create Arcade Animator", gunName + " Arcade", "overrideController", "Where to save this gun's arcade animator", folder);
        if (string.IsNullOrEmpty(path)) return;

        AnimatorOverrideController overrides = new AnimatorOverrideController(template);
        AnimatorController previousController = previous as AnimatorController;
        if (previousController != null)
        {
            for (int i = 0; i < SlotClips.Length; i++)
            {
                AnimationClip placeholder = FindTemplateClip(template, SlotClips[i]);
                AnimationClip borrowed = FindClipByStateName(previousController, SlotStateNames[i]);
                if (placeholder != null && borrowed != null) overrides[placeholder] = borrowed;
            }
        }
        AnimationClip reloadPh = FindTemplateClip(template, SlotClips[ReloadSlot]);
        AnimationClip leftPh = FindTemplateClip(template, SlotClips[ReloadLeftSlot]);
        if (reloadPh != null && leftPh != null && overrides[leftPh] == leftPh && overrides[reloadPh] != reloadPh)
        {
            overrides[leftPh] = overrides[reloadPh];
        }

        AssetDatabase.CreateAsset(overrides, path);
        AssetDatabase.SaveAssets();

        Undo.RecordObject(animator, "Assign Arcade Animator");
        animator.runtimeAnimatorController = overrides;
        EditorUtility.SetDirty(animator);
        PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
    }

    private static AnimationClip FindClipByStateName(AnimatorController controller, string[] stateNames)
    {
        foreach (string stateName in stateNames)
        {
            foreach (AnimatorControllerLayer layer in controller.layers)
            {
                foreach (ChildAnimatorState child in layer.stateMachine.states)
                {
                    if (child.state.name == stateName && child.state.motion is AnimationClip)
                    {
                        return (AnimationClip)child.state.motion;
                    }
                }
            }
        }
        return null;
    }
}
#endif
