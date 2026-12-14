using UnityEngine;
using UnityEditor;

#if UNITY_EDITOR
[CustomEditor(typeof(UCS_ArcadeGun), true)]
public class UCS_ArcadeGunEditor : Editor
{
    private Editor baseEditor;
    private SerializedProperty gunPickupProp;
    private SerializedProperty desktopReloadKeyEnabledProp;
    private SerializedProperty desktopReloadKeyProp;
    private SerializedProperty vrReloadGestureProp;
    private SerializedProperty gestureReferenceProp;
    private SerializedProperty gestureAngleProp;
    private SerializedProperty gestureHoldTimeProp;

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

        serializedObject.ApplyModifiedProperties();
    }
}
#endif
