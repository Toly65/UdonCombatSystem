
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

/// <summary>
/// VR counterpart of the desktop ammo panel: a small world-space readout lying flat in front of the mag belt's holster point
/// (bottom of the digits toward the hip, so it reads upright when looking down) that shows the reserve ammo of the mag type currently on the belt, so a player looking down to grab a mag sees how
/// many rounds (and full mags) of that type they have left. Desktop players never see it (they have the HUD panel).
///
/// Placement lives in the prefab hierarchy, not in code: parent it under the holster point (directly or under a pivot
/// object that carries the yaw), rotate it flat, and the belt's scaling and hip tracking carry it along. The only code
/// job is the left/right flip: the belt negates its x scale, which would mirror the text, so on a flip the display's
/// parent pivot (the object between the holster point and this one) is mirrored back (x scale -1, rotation reflected).
/// It has a small world-space canvas: one TextMeshProUGUI for the round count and optionally one for the type name and mag count.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class UCS_BeltAmmoDisplay : UdonSharpBehaviour
{
    [SerializeField] private UCS_MagBelt belt;
    [Tooltip("Reserve rounds of the belt's current mag type")]
    [SerializeField] private TMPro.TextMeshProUGUI countText;
    [Tooltip("Optional: type name and how many full mags the reserve makes, e.g. 'Rifle  x3'")]
    [SerializeField] private TMPro.TextMeshProUGUI detailText;

    [Header("Colors")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color lowColor = new Color(0.95f, 0.8f, 0.2f, 1f);
    [SerializeField] private Color emptyColor = new Color(0.9f, 0.2f, 0.2f, 1f);

    private VRCPlayerApi localPlayer;
    private Transform holster;
    private bool pivotCached = false;
    private Quaternion pivotBaseRotation = Quaternion.identity;
    private Vector3 pivotBaseScale = Vector3.one;
    private string shownType = null;
    private int shownCount = int.MinValue;
    private bool shownVisible = true;

    private void Start()
    {
        localPlayer = Networking.LocalPlayer;
        if (!Utilities.IsValid(localPlayer) || !localPlayer.IsUserInVR() || belt == null)
        {
            gameObject.SetActive(false);
            return;
        }

        holster = belt.GetMagazineHolsterPoint();
        if (holster == null) gameObject.SetActive(false);
    }

    // Called by UCS_MagBelt at the end of its PostLateUpdate (no update loop of its own). Text only, no placement.
    public void Tick()
    {
        // no-op until Start has found the holster, and on desktop where Start switches the display off
        if (!Utilities.IsValid(localPlayer) || holster == null) return;

        Refresh();
    }

    // Called by UCS_MagBelt when it changes side. The belt's negative x scale mirrors everything under it, so the pivot
    // between the holster point and this display is mirrored back: x scale -1 cancels the belt's, and the rotation is
    // reflected across the belt's left/right plane so a yaw that suits the left hip suits the right hip too.
    public void SetFlipped(bool flipped)
    {
        if (belt == null) return;

        Transform pivot = transform.parent;
        // never mirror the holster point itself (display parented straight to it): that would break the belt
        if (pivot == null || pivot == belt.GetMagazineHolsterPoint()) return;

        if (!pivotCached)
        {
            pivotBaseRotation = pivot.localRotation;
            pivotBaseScale = pivot.localScale;
            pivotCached = true;
        }

        if (flipped)
        {
            pivot.localRotation = new Quaternion(pivotBaseRotation.x, -pivotBaseRotation.y, -pivotBaseRotation.z, pivotBaseRotation.w);
            pivot.localScale = new Vector3(-Mathf.Abs(pivotBaseScale.x), pivotBaseScale.y, pivotBaseScale.z);
        }
        else
        {
            pivot.localRotation = pivotBaseRotation;
            pivot.localScale = pivotBaseScale;
        }
    }

    private void Refresh()
    {
        // No reserve to show without an inventory, or while it is bypassed with Unlimited Ammo: hide the label.
        UCS_AmmoInventory inventory = belt.GetAmmoInventory();
        bool visible = inventory != null && !inventory.IsUnlimitedAmmo();
        if (visible != shownVisible)
        {
            shownVisible = visible;
            SetTextsVisible(visible);
            shownCount = int.MinValue; // force a text refresh when it reappears
        }
        if (!visible) return;

        string type = belt.GetRequestedMagTypeId();
        int count = !string.IsNullOrEmpty(type) ? inventory.GetAmmoCount(type) : -1;

        if (count == shownCount && type == shownType) return;
        shownCount = count;
        shownType = type;

        int capacity = belt.GetRequestedMagCapacity();
        bool empty = count == 0;
        bool low = count > 0 && capacity > 0 && count < capacity;

        if (countText != null)
        {
            countText.text = count < 0 ? "-" : count.ToString();
            countText.color = empty ? emptyColor : (low ? lowColor : normalColor);
        }

        if (detailText != null)
        {
            if (count < 0) detailText.text = "";
            else if (capacity > 0) detailText.text = type + "  x" + (count / capacity).ToString();
            else detailText.text = type;
        }
    }

    private void SetTextsVisible(bool visible)
    {
        if (countText != null) countText.gameObject.SetActive(visible);
        if (detailText != null) detailText.gameObject.SetActive(visible);
    }
}
