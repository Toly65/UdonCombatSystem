using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

// Which VR gesture reloads an arcade gun. Pointing is measured on the Gesture Reference's
// forward axis (normally the MuzzlePoint, so "pointing" means where the barrel faces).
public enum UCS_ArcadeReloadGesture
{
    None,
    PointDown,
    PointUp,
    PointUpOrDown
}

// Mag-fed gun with a simplified, single-stage reload: no physical magazine, no slide racking.
//  - Desktop: press the reload key.
//  - VR: optionally point the gun down and/or up for a moment.
//  - Both: optionally reload by itself when empty (base "Auto Reload" setting).
//
// Animator contract (Runtime/Guns/Arcade/UCS_ArcadeTemplate.controller; guns use an
// AnimatorOverrideController of it, built from the inspector's four clip slots):
//  - Trigger "IsFiring":     one-shot fire cycle.
//  - Bool    "IsFiringLock": fire-to-empty, held (slide locked back) until the reload completes.
//  - Bool    "IsReloading":  true on every client for the length of the reload.
//  - Float   "ReloadSpeed":  reload clip length / ReloadTime, so the clip always fits the reload.
//  - Bool    "LeftHanded":   set with IsReloading; true when the holder's gun hand is the left one,
//                            so the template plays the (mirrored) left-hand reload clip.
//  - Bool    "BulletVisible": optional, mirrors the chamber state.
// Every parameter is optional: only the ones the controller has are written.
// FireGun (base) sets IsFiring / IsFiringLock on every client. The reload start is broadcast
// (NetworkedReloadStarted / NetworkedReloadStartedLeft, since the hand is only known
// to the holder); its end reaches every client through SetChamberLoaded ->
// UpdateBulletVisibility(true), and late joiners through OnDeserialization.
[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class UCS_ArcadeGun : UCS_MagFedGun
{
    // Length of the reload clip in the gun's arcade animator, written by the inspector
    // (UCS_ArcadeGunEditor) so the clip can be stretched to ReloadTime. 0 = play at normal speed.
    [SerializeField, HideInInspector] private float reloadClipLength = 0f;
    [Tooltip("The pickup that holds this gun (Primary Grip). Used for ownership and to know who holds it.")]
    [SerializeField] private VRC_Pickup gunPickup;

    [SerializeField] private bool desktopReloadKeyEnabled = true;
    [SerializeField] private KeyCode desktopReloadKey = KeyCode.Q;

    [SerializeField] private UCS_ArcadeReloadGesture vrReloadGesture = UCS_ArcadeReloadGesture.PointDown;
    [Tooltip("Transform whose forward axis is the barrel direction. Usually the MuzzlePoint.")]
    [SerializeField] private Transform gestureReference;
    [Tooltip("How far (degrees) from straight down / up the barrel may be and still count.")]
    [SerializeField] private float gestureAngle = 30f;
    [Tooltip("How long (seconds) the gun must be held in the gesture before it reloads.")]
    [SerializeField] private float gestureHoldTime = 0.2f;

    int ParamIsFiringLock = Animator.StringToHash("IsFiringLock");
    int ParamBulletVisible = Animator.StringToHash("BulletVisible");
    int ParamIsReloading = Animator.StringToHash("IsReloading");
    int ParamReloadSpeed = Animator.StringToHash("ReloadSpeed");
    int ParamLeftHanded = Animator.StringToHash("LeftHanded");
    private bool hasBulletVisibleParam;
    private bool hasFiringLockParam;
    private bool hasIsReloadingParam;
    private bool hasReloadSpeedParam;
    private bool hasLeftHandedParam;

    private bool inputPolling = false;
    private bool gestureArmed = true;
    private float gestureEnteredTime = -1f;

    protected override VRC_Pickup GetOwnershipPickup()
    {
        return gunPickup;
    }

    public VRC_Pickup GetGunPickup()
    {
        return gunPickup;
    }

    protected override void Start()
    {
        if (gunPickup == null)
        {
            gunPickup = (VRC_Pickup)GetComponentInChildren(typeof(VRC_Pickup));
        }

        if (GunAnimator != null)
        {
            foreach (AnimatorControllerParameter p in GunAnimator.parameters)
            {
                if (p.nameHash == ParamBulletVisible) hasBulletVisibleParam = true;
                if (p.nameHash == ParamIsFiringLock) hasFiringLockParam = true;
                if (p.nameHash == ParamIsReloading) hasIsReloadingParam = true;
                if (p.nameHash == ParamReloadSpeed) hasReloadSpeedParam = true;
                if (p.nameHash == ParamLeftHanded) hasLeftHandedParam = true;
            }
        }

        base.Start();
    }

    // ---- reload input (local holder only) ----

    private bool IsHeldByLocalPlayer()
    {
        VRCPlayerApi local = Networking.LocalPlayer;
        return Utilities.IsValid(local) && gunPickup != null && gunPickup.IsHeld && GetPickupOwner() == local;
    }

    private void StartInputPolling()
    {
        if (inputPolling || !IsHeldByLocalPlayer())
        {
            return;
        }

        bool inVR = Networking.LocalPlayer.IsUserInVR();
        bool wantsInput = inVR ? vrReloadGesture != UCS_ArcadeReloadGesture.None : desktopReloadKeyEnabled;
        if (!wantsInput)
        {
            return;
        }

        inputPolling = true;
        gestureArmed = true;
        gestureEnteredTime = -1f;
        _PollReloadInput();
    }

    // Self-rescheduling per-frame loop that only runs while the local player holds the gun.
    public void _PollReloadInput()
    {
        if (!inputPolling)
        {
            return;
        }

        if (!IsHeldByLocalPlayer())
        {
            inputPolling = false;
            return;
        }

        if (Networking.LocalPlayer.IsUserInVR())
        {
            PollReloadGesture();
        }
        else if (desktopReloadKeyEnabled && Input.GetKeyDown(desktopReloadKey))
        {
            RequestReload();
        }

        SendCustomEventDelayedFrames(nameof(_PollReloadInput), 1);
    }

    private void PollReloadGesture()
    {
        Transform reference = gestureReference != null ? gestureReference : transform;
        float minDot = Mathf.Cos(gestureAngle * Mathf.Deg2Rad);
        float upDot = Vector3.Dot(reference.forward, Vector3.up);

        bool inGesture = false;
        if (vrReloadGesture == UCS_ArcadeReloadGesture.PointDown || vrReloadGesture == UCS_ArcadeReloadGesture.PointUpOrDown)
        {
            inGesture = -upDot >= minDot;
        }
        if (!inGesture && (vrReloadGesture == UCS_ArcadeReloadGesture.PointUp || vrReloadGesture == UCS_ArcadeReloadGesture.PointUpOrDown))
        {
            inGesture = upDot >= minDot;
        }

        if (!inGesture)
        {
            // leaving the gesture re-arms it, so holding the pose reloads once, not repeatedly
            gestureArmed = true;
            gestureEnteredTime = -1f;
            return;
        }

        if (!gestureArmed)
        {
            return;
        }

        if (gestureEnteredTime < 0f)
        {
            gestureEnteredTime = Time.time;
        }

        if (Time.time - gestureEnteredTime >= gestureHoldTime)
        {
            gestureArmed = false;
            RequestReload();
        }
    }

    // Public so UI buttons or other behaviours can request a reload for the local holder.
    public void RequestReload()
    {
        if (!IsPickupOwner() || isReloading || InfiniteMagazine || CurrentAmmo >= GetMaxAmmo())
        {
            return;
        }

        StartReload();
    }

    // ---- reload sequence ----

    public override void ReloadGun()
    {
        // runs on the owner (StartReload); broadcast the cosmetic part to everyone
        RequestSerialization();
        // only the holder knows which hand the gun is in, so it picks the event
        bool leftHand = gunPickup != null && gunPickup.currentHand == VRC_Pickup.PickupHand.Left;
        SendCustomNetworkEvent(VRC.Udon.Common.Interfaces.NetworkEventTarget.All, leftHand ? nameof(NetworkedReloadStartedLeft) : nameof(NetworkedReloadStarted));
        SendCustomEventDelayedSeconds(nameof(CompleteReload), ReloadTime);
    }

    public void NetworkedReloadStarted()
    {
        StartReloadEffects(false);
    }

    public void NetworkedReloadStartedLeft()
    {
        StartReloadEffects(true);
    }

    private void StartReloadEffects(bool leftHand)
    {
        PullMagazine();
        SendCustomEventDelayedSeconds(nameof(_PlayMagInsert), ReloadTime * 0.5f);

        if (GunAnimator != null && hasLeftHandedParam)
        {
            GunAnimator.SetBool(ParamLeftHanded, leftHand);
        }
        SetAnimatorReloading(true);
    }

    private void SetAnimatorReloading(bool reloading)
    {
        if (GunAnimator == null)
        {
            return;
        }

        if (reloading && hasReloadSpeedParam)
        {
            float speed = reloadClipLength > 0f && ReloadTime > 0f ? reloadClipLength / ReloadTime : 1f;
            GunAnimator.SetFloat(ParamReloadSpeed, speed);
        }

        if (hasIsReloadingParam)
        {
            GunAnimator.SetBool(ParamIsReloading, reloading);
        }
    }

    public override void OnDeserialization()
    {
        // late joiners and dropped events: follow the synced reload flag
        if (GunAnimator != null && hasIsReloadingParam && GunAnimator.GetBool(ParamIsReloading) != isReloading)
        {
            SetAnimatorReloading(isReloading);
        }
    }

    public void _PlayMagInsert()
    {
        InsertMagazine();
    }

    public override void CompleteReload()
    {
        // the delayed event is local to whoever started the reload; ignore it if the gun changed hands meanwhile
        if (!IsPickupOwner() || !isReloading)
        {
            return;
        }

        base.CompleteReload();
    }

    protected override void UpdateBulletVisibility(bool visible)
    {
        if (GunAnimator == null)
        {
            return;
        }

        if (hasBulletVisibleParam)
        {
            GunAnimator.SetBool(ParamBulletVisible, visible);
        }

        // a freshly chambered round ends the fire-to-empty pose and the reload on every client
        if (visible)
        {
            if (hasFiringLockParam) GunAnimator.SetBool(ParamIsFiringLock, false);
            if (hasIsReloadingParam) GunAnimator.SetBool(ParamIsReloading, false);
        }
    }

    // ---- pickup lifecycle ----

    public override void Pickup()
    {
        base.Pickup();
        // ownership can land a frame later on non-master pickups
        SendCustomEventDelayedFrames(nameof(_ResolvePostPickup), 1);
    }

    public void _ResolvePostPickup()
    {
        StartInputPolling();
    }

    public override void OnOwnershipTransferred(VRCPlayerApi player)
    {
        if (player == Networking.LocalPlayer)
        {
            StartInputPolling();
        }
    }

    public override void Drop()
    {
        inputPolling = false;
        base.Drop();
    }
}
