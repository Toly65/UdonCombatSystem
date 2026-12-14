
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
[RequireComponent(typeof(VRC_Pickup))]

public class UCS_MagPickup : UdonSharpBehaviour
{
    [SerializeField] private UCS_Mag mag; //reference to the mag script on the mag prefab, which will handle ammo count and despawning
    [SerializeField] private UCS_MagPool magPool; //reference to the mag pool
    [SerializeField]private VRC_Pickup magPickup;
    [Tooltip("VRChat uses one ExactGrip for both hands, so a mag set up for a left-hand palm hold sits through the right palm. " +
             "When set, grabbing with the right hand uses this grip instead (the left-hand grip rotated 180 degrees about the mag's front-back axis).")]
    [SerializeField] private Transform rightHandGrip;
    private Transform leftHandGrip;
    private VRCPlayerApi cachedPickupOwner;
    private UCS_MagSocket lastSocketPulledFrom;
    private bool bankingOnPickup;
    // manager responsibilities merged into UCS_Mag; no separate mag manager required

    // visuals are handled by `UCS_Mag` now

    private void Start()
    {
        if (magPickup == null)
        {
            magPickup = (VRC_Pickup)GetComponent(typeof(VRC_Pickup));
        }
        if (magPickup != null)
        {
            leftHandGrip = magPickup.ExactGrip;
            // VR lets go with the grip like the guns do (AutoDetect turns autohold on for an ExactGrip); desktop holds
            VRCPlayerApi local = Networking.LocalPlayer;
            if (local != null) magPickup.AutoHold = local.IsUserInVR() ? VRC_Pickup.AutoHoldMode.No : VRC_Pickup.AutoHoldMode.Yes;
        }

        UpdatePickupOwner();
        ApplyPickupState();
    }

    // ponytail: VRChat may read ExactGrip only at the moment of the grab, so pick the grip on the grab
    // press (before the grab) as well as in OnPickup (after it).
    public override void InputGrab(bool value, VRC.Udon.Common.UdonInputEventArgs args)
    {
        if (value && magPickup != null && !magPickup.IsHeld)
        {
            UseGripForHand(args.handType == VRC.Udon.Common.HandType.RIGHT);
        }
    }

    private void UseGripForHand(bool right)
    {
        if (rightHandGrip == null || magPickup == null)
        {
            return;
        }

        magPickup.ExactGrip = right ? rightHandGrip : leftHandGrip;
    }

    private void UpdatePickupOwner()
    {
        if (magPickup == null) return;
        VRCPlayerApi owner = Networking.GetOwner(magPickup.gameObject);
        if (owner != null)
        {
            cachedPickupOwner = owner;
        }
    }

    // Whether the pickup is currently grabbed by ANY player (synced across clients via
    // VRC_Pickup.IsHeld). Used by the mag's abandoned-mag cleanup, which must not trust the
    // local (non-synced) isHeld flag.
    public bool IsPickupHeld()
    {
        if (magPickup == null)
        {
            magPickup = (VRC_Pickup)GetComponent(typeof(VRC_Pickup));
        }
        return magPickup != null && magPickup.IsHeld;
    }

    public override void OnOwnershipTransferred(VRCPlayerApi player)
    {
        // This behaviour is on the pickup child — the same GameObject that carries the Rigidbody
        // and VRCObjectSync. Networking.SetOwner is async, so a freshly inserted mag's pickup child
        // can stay owned by the old owner (master) for a while; during that window the child's
        // VRCObjectSync is authoritative for the rigidbody and keeps forcing it non-kinematic. This
        // is the precise moment the child becomes ours and VRCObjectSync switches to local-authority
        // — re-apply the socketed physics now so it sticks (and is synced to remote clients).
        if (player == null)
        {
            return;
        }

        if (player != Networking.LocalPlayer)
        {
            // Another player grabbed our belt's preview mag. Their OnPickup can't reach our belt
            // (sourceBelt is local), so release it here or the belt never spawns a new one.
            UCS_MagBelt belt = mag != null ? mag.GetSourceBelt() : null;
            if (belt != null)
            {
                belt.OnPreviewMagTaken(mag);
            }
            return;
        }

        if (mag == null)
        {
            return;
        }

        // Use the socket as the source of truth — mag.IsSocketed() can be clobbered by a stale
        // OnDeserialization (syncedSocketed) during the latency window.
        UCS_MagSocket socket = mag.GetSocket();
        bool isSocketed = socket != null && socket.GetCurrentMag() == mag;
        if (!isSocketed)
        {
            // grabbed before ownership landed: the sync ignored the kinematic request, so repeat it
            if (magPickup != null && magPickup.IsHeld)
            {
                SetHeldPhysics();
            }
            return;
        }

        mag.ReassertSocketedPhysics();
    }

    private void SetHeldPhysics()
    {
        mag.SetPickupUseGravity(false);
        mag.SetPickupKinematic(true);
        mag.SetPickupDetectCollisions(true);
    }

    public override void PostLateUpdate()
    {
        ApplyPickupState();
    }

    private void ApplyPickupState()
    {
        if (magPickup == null)
        {
            return;
        }

        // ponytail: the socket is the only reliable source of truth here. mag.IsSocketed() is a
        // local bool that OnDeserialization clobbers from syncedSocketed, so it disagrees with the
        // socket whenever a network update lands (e.g. during a gun drop).
        UCS_MagSocket socket = mag != null ? mag.GetSocket() : null;
        bool isSocketed = socket != null && socket.GetCurrentMag() == mag;
        bool allowPickup = !isSocketed;

        if (isSocketed)
        {
            allowPickup = socket.IsGunHeld() && Networking.IsOwner(mag.gameObject);
        }

        magPickup.pickupable = allowPickup;
    }

    public override void OnPickup()
    {
        bankingOnPickup = false;
        if (TryBankOnDesktopPickup())
        {
            return;
        }

        if (magPickup != null)
        {
            UseGripForHand(magPickup.currentHand == VRC_Pickup.PickupHand.Right);
        }


        // If this mag was socketed, tell the socket to eject it first so ammo transfer and state are handled.
        if (mag != null && mag.IsSocketed())
        {
            UCS_MagSocket socket = mag.GetSocket();
            if (socket != null)
            {
                lastSocketPulledFrom = socket;
                socket.EjectMag();
                socket.NotifyMagPulledFromSocket(mag);
            }
        }
        else if (mag != null && lastSocketPulledFrom != null)
        {
            lastSocketPulledFrom.NotifyMagPickedUpAfterDrop(mag);
        }

        if (mag != null)
        {
            mag.SetHeld(true);
            mag.ClearReturnToPool();

            // a held pickup must not be simulated or it shakes in the hand; OnDrop puts physics back
            SetHeldPhysics();

            UCS_MagBelt sourceBelt = mag.GetSourceBelt();
            if (sourceBelt != null)
            {
                sourceBelt.OnMagPickedUpFromBelt(mag);
            }
        }

        if (mag != null)
        {
            mag.SetWorldVisible(true);
        }

        ApplyPickupState();
    }

    public override void OnDrop()
    {
        // the forced drop from TryBankOnDesktopPickup; the mag is already back in its pool
        if (bankingOnPickup)
        {
            bankingOnPickup = false;
            return;
        }

        if (TryReturnToSourcePoolOnDesktopDrop())
        {
            ApplyPickupState();
            return;
        }

        if (mag != null && lastSocketPulledFrom != null)
        {
            lastSocketPulledFrom.NotifyMagDroppedAfterSocketPull(mag);
        }

        if (mag != null && !mag.IsSocketed())
        {
            mag.MarkDropped();
        }

        if (mag != null)
        {
            mag.SetHeld(false);
            if (!mag.IsSocketed())
            {
                mag.SetWorldVisible(true);
                // re-enable gravity and restore kinematic state when dropped
                mag.SetPickupUseGravity(true);
                mag.SetPickupKinematic(false);
                mag.SetPickupDetectCollisions(true);
            }
        }

        ApplyPickupState();
    }

    // Desktop players can't work a belt, so on maps that use an ammo inventory (the mag's pool has one) picking a loose
    // mag up banks it: drop it first so the pickup can be disabled, then the pool takes it back and credits its rounds.
    private bool TryBankOnDesktopPickup()
    {
        VRCPlayerApi local = Networking.LocalPlayer;
        if (mag == null || magPickup == null || !Utilities.IsValid(local) || local.IsUserInVR() || mag.IsSocketed())
        {
            return false;
        }

        UCS_MagPool pool = magPool != null ? magPool : mag.GetMagPool();
        if (pool == null || pool.GetAmmoInventory() == null)
        {
            return false;
        }

        bankingOnPickup = true; // OnDrop may fire inside Drop() or a frame later; either way it must skip its own return
        magPickup.Drop();
        lastSocketPulledFrom = null;
        pool.ReturnMagToPool(mag);
        return true;
    }

    private bool TryReturnToSourcePoolOnDesktopDrop()
    {
        if (mag == null)
        {
            return false;
        }
        UpdatePickupOwner();
        // Only allow desktop (non-VR) owner to return mag to pool, and only if we're the owner locally.
        if (cachedPickupOwner == null || cachedPickupOwner != Networking.LocalPlayer || cachedPickupOwner.IsUserInVR())
        {
            return false;
        }

        if (magPool == null)
        {
            return false;
        }

        lastSocketPulledFrom = null;
        magPool.ReturnMagToPool(mag);
        return true;
    }

    public void Despawn()
    {
        if (mag != null)
        {
            mag.ResetForPool();
        }

        UCS_MagPool returnPool = magPool;
        if (returnPool == null && mag != null)
        {
            returnPool = mag.GetMagPool();
        }

        if (returnPool != null)
        {
            returnPool.ReturnMagToPool(gameObject);
        }
    }
}
