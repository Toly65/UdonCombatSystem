
using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.Udon;
[UdonBehaviourSyncMode(BehaviourSyncMode.NoVariableSync)]

public class UCS_MagBelt : UdonSharpBehaviour
{
    [SerializeField] private Transform BeltHipBone;

    [SerializeField] private Transform MagazineHolsterPoint;
    [SerializeField] private UCS_AmmoInventory ammoInventory;
    [SerializeField] private string requestedMagTypeId = "";
    private UCS_MagPool activeMagPool;

    //switch between left and right handed
    [SerializeField] private bool flipBelt = false;
    [Tooltip("Move the belt to whichever hand is free: pistol in the left hand puts mags on the right, holding only the front grip " +
             "of a rifle puts them on the trigger-hand side. Both hands busy or both free keeps the last side. Flip Belt is the starting side.")]
    [SerializeField] private bool followFreeHand = true;

    [Header("Deposit Feedback")]
    [Tooltip("Swapped to Deposit Ready Material, with a buzz in that hand, while a held mag is in the deposit zone (like a stow point)")]
    [SerializeField] private Renderer holsterRenderer;
    [SerializeField] private Material depositReadyMaterial;
    private Material holsterDefaultMaterial;

    [SerializeField] private bool UseFullHipRotation = false; //if true, the belt will match the full rotation of the hips, which can be useful for certain avatar types, but can cause jitter on others. If false, the belt will only match the yaw rotation of the hips, which is more stable for most avatars.
    private VRCPlayerApi localPlayer;
    private UCS_BeltAmmoDisplay ammoDisplay; // driven from this PostLateUpdate so there is a single per-frame update

    private bool beltFlipped = false;
    private GameObject currentPreviewMag;
    private UCS_Mag currentPreviewMagData;
    private Collider[] beltColliders;
    private Rigidbody[] beltRigidbodies;
    private Vector3 baseLocalScale = Vector3.one;
    private float avatarScaleMultiplier = 1f;
    private float referenceEyeHeightAsMeters = -1f;
    // cached values to avoid creating temporaries in the update loop
    private Vector3 cachedHipPosition = Vector3.zero;
    private Quaternion cachedHipRotation = Quaternion.identity;
    // Some avatars rig the hips backwards or upside down. Same fix as the stow system's playerTrackingParenting:
    // measure the hip bone against the (always upright, forward-facing) player rotation once per avatar.
    private Quaternion hipFix = Quaternion.identity;

    private const float MinValidEyeHeight = 0.01f;

    private UCS_Mag TryGetMagData(GameObject magObject)
    {
        if (magObject == null)
        {
            return null;
        }

        UCS_Mag magData = magObject.GetComponent<UCS_Mag>();
        if (magData == null)
        {
            magData = magObject.GetComponentInChildren<UCS_Mag>(true);
        }

        return magData;
    }

    public bool IsMagCloseToHolster(UCS_Mag mag, float maxDistance)
    {
        if (mag == null || MagazineHolsterPoint == null)
        {
            return false;
        }

        Transform pickupRoot = mag.GetPickupRootTransform();
        if (pickupRoot == null)
        {
            return false;
        }

        return Vector3.Distance(pickupRoot.position, MagazineHolsterPoint.position) <= maxDistance;
    }

    public Transform GetMagazineHolsterPoint()
    {
        return MagazineHolsterPoint;
    }

    // Read-only state for the belt ammo display.
    public UCS_AmmoInventory GetAmmoInventory() { return ammoInventory; }
    public string GetRequestedMagTypeId() { return activeMagPool != null ? activeMagPool.GetResolvedAmmoInventoryTypeId() : requestedMagTypeId; }
    public int GetRequestedMagCapacity() { return activeMagPool != null ? activeMagPool.GetMaxAmmo() : 0; }
    public Transform GetHipPoint() { return BeltHipBone != null ? BeltHipBone : transform; }
    public bool IsPreviewMag(UCS_Mag mag) { return mag != null && mag == currentPreviewMagData; }

    // Called by UCS_MagBeltTrigger: same feedback as a stow point becoming receptive.
    public void ShowDepositReady(VRC_Pickup.PickupHand hand)
    {
        if (holsterRenderer != null && depositReadyMaterial != null) holsterRenderer.sharedMaterial = depositReadyMaterial;
        if (Utilities.IsValid(localPlayer) && hand != VRC_Pickup.PickupHand.None) localPlayer.PlayHapticEventInHand(hand, 0.1f, 1f, 1f);
    }

    public void ClearDepositReady()
    {
        if (holsterRenderer != null && holsterDefaultMaterial != null) holsterRenderer.sharedMaterial = holsterDefaultMaterial;
    }

    private void AlignPreviewMagToHolster()
    {
        if (currentPreviewMagData == null || MagazineHolsterPoint == null)
        {
            return;
        }

        if (currentPreviewMagData.IsHeld())
        {
            return;
        }

        // Belt preview mags should always be physics-locked while holstered.
        currentPreviewMagData.SetPickupUseGravity(false);
        currentPreviewMagData.SetPickupKinematic(true);

        // Preview mags should never stay socketed. If stale sync toggles socketed/hidden
        // state (often on first acquire), force preview state back before alignment.
        if (currentPreviewMagData.IsSocketed())
        {
            currentPreviewMagData.ClearSocket();
            currentPreviewMagData.SetSocketed(false);
            currentPreviewMagData.SetHeld(false);
            currentPreviewMagData.SetWorldVisible(true);
            currentPreviewMagData.SetPickupUseGravity(false);
            currentPreviewMagData.SetPickupKinematic(true);
        }

        Transform pickupRoot = currentPreviewMagData.GetPickupRootTransform();
        if (pickupRoot != null)
        {
            pickupRoot.SetPositionAndRotation(MagazineHolsterPoint.position, MagazineHolsterPoint.rotation);
        }
    }

    void Start()
    {
        localPlayer = Networking.LocalPlayer;
        if (holsterRenderer != null) holsterDefaultMaterial = holsterRenderer.sharedMaterial;
        baseLocalScale = transform.localScale;
        avatarScaleMultiplier = 1f;
        beltColliders = GetComponentsInChildren<Collider>(true);
        beltRigidbodies = GetComponentsInChildren<Rigidbody>(true);
        ammoDisplay = GetComponentInChildren<UCS_BeltAmmoDisplay>(true);
        DisableBeltPhysics();
        FlipBelt(flipBelt);
        UpdateAvatarScale(localPlayer);
        CalibrateHip();
    }

    public void CalibrateHip()
    {
        if (!Utilities.IsValid(localPlayer)) return;
        // Hip orientation in player space, snapped to the nearest axis-aligned rotation so only the rig's constant
        // flip is cancelled and the live pose (any lean under 45 degrees) survives.
        Quaternion local = Quaternion.Inverse(localPlayer.GetRotation()) * localPlayer.GetBoneRotation(HumanBodyBones.Hips);
        Vector3 forward = SnapAxis(local * Vector3.forward);
        Vector3 up = SnapAxis(local * Vector3.up);
        hipFix = Mathf.Abs(Vector3.Dot(forward, up)) > 0.5f ? Quaternion.identity : Quaternion.Inverse(Quaternion.LookRotation(forward, up));
    }

    private Vector3 SnapAxis(Vector3 v)
    {
        float x = Mathf.Abs(v.x);
        float y = Mathf.Abs(v.y);
        float z = Mathf.Abs(v.z);
        if (x >= y && x >= z) return new Vector3(Mathf.Sign(v.x), 0f, 0f);
        if (y >= z) return new Vector3(0f, Mathf.Sign(v.y), 0f);
        return new Vector3(0f, 0f, Mathf.Sign(v.z));
    }

    private void UpdateAvatarScale(VRCPlayerApi player)
    {
        if (player == null || !player.isLocal)
        {
            return;
        }

        float currentEyeHeightAsMeters = player.GetAvatarEyeHeightAsMeters();
        if (currentEyeHeightAsMeters <= MinValidEyeHeight || float.IsNaN(currentEyeHeightAsMeters) || float.IsInfinity(currentEyeHeightAsMeters))
        {
            avatarScaleMultiplier = 1f;
            ApplyBeltScale();
            return;
        }

        if (referenceEyeHeightAsMeters <= MinValidEyeHeight || float.IsNaN(referenceEyeHeightAsMeters) || float.IsInfinity(referenceEyeHeightAsMeters))
        {
            referenceEyeHeightAsMeters = currentEyeHeightAsMeters;
        }

        avatarScaleMultiplier = Mathf.Max(MinValidEyeHeight, currentEyeHeightAsMeters / referenceEyeHeightAsMeters);
        ApplyBeltScale();
    }

    private void ApplyBeltScale()
    {
        Vector3 scaledScale = baseLocalScale * avatarScaleMultiplier;
        if (beltFlipped)
        {
            scaledScale.x = -Mathf.Abs(scaledScale.x);
        }

        if (float.IsNaN(scaledScale.x) || float.IsInfinity(scaledScale.x) || float.IsNaN(scaledScale.y) || float.IsInfinity(scaledScale.y) || float.IsNaN(scaledScale.z) || float.IsInfinity(scaledScale.z))
        {
            return;
        }

        transform.localScale = scaledScale;
    }

    private void DisableBeltPhysics()
    {
        if (beltColliders != null)
        {
            for (int i = 0; i < beltColliders.Length; i++)
            {
                // triggers stay on: the holster's deposit zone (UCS_MagBeltTrigger) is one
                if (beltColliders[i] != null && !beltColliders[i].isTrigger)
                {
                    beltColliders[i].enabled = false;
                }
            }
        }

        if (beltRigidbodies != null)
        {
            for (int i = 0; i < beltRigidbodies.Length; i++)
            {
                if (beltRigidbodies[i] != null)
                {
                    // VRCObjectSync keeps its own copy of the kinematic/gravity state and reverts any
                    // direct write to Rigidbody.isKinematic / .useGravity every update (see the
                    // ClientSim warning "Rigidbody.isKinematic was set outside of
                    // VRCObjectSync.SetKinematic method!"). That state is network-synced, so direct
                    // writes only visibly lose against real remote clients.
                    VRCObjectSync sync = beltRigidbodies[i].GetComponent<VRCObjectSync>();
                    if (sync != null)
                    {
                        sync.SetGravity(false);
                        sync.SetKinematic(true);
                    }
                    else
                    {
                        beltRigidbodies[i].useGravity = false;
                        beltRigidbodies[i].isKinematic = true;
                    }
                }
            }
        }
    }

    public override void PostLateUpdate()
    {
        //we use post late because it's after the avatar bones have been updated
        if (localPlayer != null && BeltHipBone != null)
        {
            cachedHipPosition = localPlayer.GetBonePosition(HumanBodyBones.Hips);
            cachedHipRotation = localPlayer.GetBoneRotation(HumanBodyBones.Hips) * hipFix;
            BeltHipBone.position = cachedHipPosition;
            if (UseFullHipRotation)
            {
                BeltHipBone.rotation = cachedHipRotation;
            }
            else
            {
                // Only match the yaw rotation for more stable behavior
                float yaw = cachedHipRotation.eulerAngles.y;
                BeltHipBone.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
        }

        AlignPreviewMagToHolster();

        // after the holster has moved, so the readout doesn't lag a frame
        if (ammoDisplay != null) ammoDisplay.Tick();
    }

    // Called by guns when one of their grips is grabbed or released. Deferred a frame because the
    // hand isn't registered as holding (or no longer holding) the pickup yet inside OnPickup/OnDrop.
    public void RequestSideRefresh()
    {
        if (followFreeHand)
        {
            SendCustomEventDelayedFrames(nameof(RefreshSide), 1);
        }
    }

    public void RefreshSide()
    {
        if (!Utilities.IsValid(localPlayer))
        {
            return;
        }

        // ponytail: any held pickup counts as busy; both busy or both free keeps the last side
        bool leftBusy = localPlayer.GetPickupInHand(VRC_Pickup.PickupHand.Left) != null;
        bool rightBusy = localPlayer.GetPickupInHand(VRC_Pickup.PickupHand.Right) != null;
        if (leftBusy != rightBusy)
        {
            // the unflipped belt sits on the left hip
            FlipBelt(leftBusy);
        }
    }

    public void RequestMagType(string magTypeId)
    {
        requestedMagTypeId = magTypeId;

        if (currentPreviewMagData != null && (currentPreviewMagData.IsHeld() || currentPreviewMagData.IsSocketed()))
        {
            currentPreviewMag = null;
            currentPreviewMagData = null;
        }

        if (currentPreviewMag != null && activeMagPool != null)
        {
            activeMagPool.ReturnMagToPool(currentPreviewMag);
        }

        currentPreviewMag = null;
        currentPreviewMagData = null;

        if (activeMagPool == null || MagazineHolsterPoint == null || string.IsNullOrEmpty(magTypeId))
        {
            return;
        }

        // Acquire a preview mag owned by the local player so synced state updates correctly
        currentPreviewMag = activeMagPool.AcquireFullMag(Networking.LocalPlayer);
        if (currentPreviewMag == null)
        {
            return;
        }

        currentPreviewMagData = TryGetMagData(currentPreviewMag);
        if (currentPreviewMagData != null)
        {
            // Ensure a reused pooled mag cannot keep stale socket state when used as a belt preview.
            currentPreviewMagData.ClearSocket();
            currentPreviewMagData.SetInUse(true);
            currentPreviewMagData.SetSourceBelt(this);
            currentPreviewMagData.ClearReturnToPool();

            Transform pickupRoot = currentPreviewMagData.GetPickupRootTransform();
            if (pickupRoot != null && MagazineHolsterPoint != null)
            {
                pickupRoot.SetPositionAndRotation(MagazineHolsterPoint.position, MagazineHolsterPoint.rotation);
            }
            // disable gravity and make kinematic on the preview pickup so it doesn't fall or jitter
            currentPreviewMagData.SetPickupUseGravity(false);
            currentPreviewMagData.SetPickupKinematic(true);
        }
        if (currentPreviewMagData != null)
        {
            currentPreviewMagData.SetHeld(false);
            currentPreviewMagData.SetSocketed(false);
            currentPreviewMagData.SetWorldVisible(true);
            currentPreviewMagData.SetPickupRootActive(true);
            currentPreviewMagData.SetPickupVisualVisible(true);
            // SetSocketed(false) restores dynamic physics, so force belt-preview physics again.
            currentPreviewMagData.SetPickupUseGravity(false);
            currentPreviewMagData.SetPickupKinematic(true);
        }

        AlignPreviewMagToHolster();
    }

    public void OnMagPickedUpFromBelt(UCS_Mag mag)
    {
        if (mag == null)
        {
            return;
        }

        FillFromInventory(mag);

        if (currentPreviewMag == mag.gameObject)
        {
            currentPreviewMag = null;
            currentPreviewMagData = null;
            SendCustomEventDelayedFrames(nameof(RespawnRequestedPreview), 1);
        }
        // physics stays off while the mag is held; UCS_MagPickup.OnDrop restores it
    }

    // Loads the mag from this belt's ammo inventory, same as the owner grabbing it. Only the pickup child changes
    // owner on a grab, so we still own the mag root and its synced ammo count.
    private void FillFromInventory(UCS_Mag mag)
    {
        if (ammoInventory == null)
        {
            return;
        }

        UCS_MagPool pool = mag.GetMagPool();
        string inventoryTypeId = pool != null ? pool.GetResolvedAmmoInventoryTypeId() : mag.GetMagTypeId();
        int availableAmmo = ammoInventory.GetAmmoCount(inventoryTypeId);
        int fillAmount = Mathf.Min(mag.GetMaxAmmo(), Mathf.Max(0, availableAmmo));
        mag.SetCurrentAmmo(fillAmount);

        if (fillAmount > 0)
        {
            ammoInventory.ConsumeAmmo(inventoryTypeId, fillAmount);
        }
    }

    // Another player took our preview mag (its pickup changed owner). Let it go without pooling it
    // (it's in their hand now), charge it to our inventory, and put a fresh one on the belt.
    public void OnPreviewMagTaken(UCS_Mag mag)
    {
        if (mag == null || mag != currentPreviewMagData)
        {
            return;
        }

        FillFromInventory(mag);
        mag.SetSourceBelt(null);
        currentPreviewMag = null;
        currentPreviewMagData = null;
        RespawnRequestedPreview();
    }

    public bool ReturnMagToBelt(UCS_Mag mag)
    {
        if (mag == null)
        {
            return false;
        }

        if (mag.IsSocketed())
        {
            return false;
        }

        UCS_MagPool magPool = mag.GetMagPool();
        if (magPool == null)
        {
            magPool = activeMagPool;
        }

        if (magPool == null)
        {
            return false;
        }

        // the belt's inventory is the one its mags fill from, so deposits land there even if the pool has none (or another)
        if (ammoInventory != null)
        {
            int rounds = mag.GetCurrentAmmo();
            if (rounds > 0) ammoInventory.AddAmmo(magPool.GetResolvedAmmoInventoryTypeId(), rounds);
            mag.SetCurrentAmmo(0);
        }

        magPool.ReturnMagToPool(mag);
        // the mag deactivates inside the zone, so the trigger never sees it leave
        ClearDepositReady();

        RespawnRequestedPreview();
        return true;
    }

    public void SetRequestedMagSource(string magTypeId, UCS_MagPool magPool)
    {
        if (currentPreviewMag != null && activeMagPool != null)
        {
            activeMagPool.ReturnMagToPool(currentPreviewMag);
        }

        currentPreviewMag = null;
        currentPreviewMagData = null;

        activeMagPool = magPool;
        requestedMagTypeId = magTypeId;

        if (!string.IsNullOrEmpty(requestedMagTypeId) && activeMagPool != null)
        {
            RequestMagType(requestedMagTypeId);
        }
    }

    public void RespawnRequestedPreview()
    {
        if (string.IsNullOrEmpty(requestedMagTypeId))
        {
            return;
        }

        if (currentPreviewMag != null)
        {
            return;
        }

        RequestMagType(requestedMagTypeId);
    }

    public void ClearRequestedMag()
    {
        requestedMagTypeId = "";

        if (currentPreviewMag != null && activeMagPool != null)
        {
            activeMagPool.ReturnMagToPool(currentPreviewMag);
        }

        currentPreviewMag = null;
        currentPreviewMagData = null;
        activeMagPool = null;
    }

    private void FlipBelt(bool flip)
    {
        if (flip && !beltFlipped)
        {
            beltFlipped = true;
            ApplyBeltScale();
            if (ammoDisplay != null) ammoDisplay.SetFlipped(true);
        }
        else if (!flip && beltFlipped)
        {
            beltFlipped = false;
            ApplyBeltScale();
            if (ammoDisplay != null) ammoDisplay.SetFlipped(false);
        }
    }

    public override void OnAvatarEyeHeightChanged(VRCPlayerApi player, float prevEyeHeightAsMeters)
    {
        base.OnAvatarEyeHeightChanged(player, prevEyeHeightAsMeters);
        if (player != null && player.isLocal)
        {
            FlipBelt(flipBelt);
            RequestSideRefresh();
            UpdateAvatarScale(player);
            // also fires on avatar change; one frame late because the new bones aren't posed yet
            SendCustomEventDelayedFrames(nameof(CalibrateHip), 1);
        }
    }


}
