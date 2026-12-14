using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.Udon;

// Sits on the grenade's pickup (VRCPickup + Rigidbody + VRCObjectSync) and forwards to UCS_Grenade on the
// always-active parent. Kept stateless because this object is enabled/disabled by stowing and despawning.
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
[RequireComponent(typeof(VRC_Pickup))]
public class UCS_GrenadePickup : UdonSharpBehaviour
{
    [SerializeField] private UCS_Grenade grenade;
    private VRC_Pickup pickup;
    private UCS_PoolItemRules rules; // optional claimant-only pickup, found on the pool above this grenade
    private bool rejectedPickup;
    // A held pickup must not be simulated: a non-kinematic one shakes when the hand moves. Physics is
    // switched off on pickup and put back on drop. The sync owns that state, so it goes through it.
    private Rigidbody body;
    private VRCObjectSync sync;
    private bool restKinematic;
    private bool restGravity;

    private void Start()
    {
        pickup = (VRC_Pickup)GetComponent(typeof(VRC_Pickup));
        body = (Rigidbody)GetComponent(typeof(Rigidbody));
        sync = (VRCObjectSync)GetComponent(typeof(VRCObjectSync));
        if (body != null)
        {
            restKinematic = body.isKinematic;
            restGravity = body.useGravity;
        }
        rules = GetComponentInParent<UCS_PoolItemRules>();
        VRCPlayerApi local = Networking.LocalPlayer;
        // desktop holds until thrown, matching the guns
        if (local != null) pickup.AutoHold = local.IsUserInVR() ? VRC_Pickup.AutoHoldMode.No : VRC_Pickup.AutoHoldMode.Yes;
    }

    public override void OnPickup()
    {
        if (rules != null && !rules.AllowPickup(gameObject))
        {
            rejectedPickup = true;
            pickup.Drop();
            return;
        }
        SetHeldPhysics(true);
        grenade.OnPickedUp();
        // stops the free hand grabbing the pickup instead of the pin physbone
        pickup.pickupable = false;
    }

    public override void OnDrop()
    {
        if (rejectedPickup) { rejectedPickup = false; return; } // the grenade never saw this pickup
        pickup.pickupable = true;
        SetHeldPhysics(false);
        grenade.OnDropped();
    }

    private void SetHeldPhysics(bool held)
    {
        if (body == null) return;
        bool kinematic = held || restKinematic;
        bool gravity = !held && restGravity;
        if (sync == null)
        {
            body.isKinematic = kinematic;
            body.useGravity = gravity;
            return;
        }
        if (!Networking.IsOwner(sync.gameObject)) Networking.SetOwner(Networking.LocalPlayer, sync.gameObject);
        if (body.isKinematic != kinematic) sync.SetKinematic(kinematic);
        if (body.useGravity != gravity) sync.SetGravity(gravity);
    }

    public override void OnPickupUseDown()
    {
        grenade.OnUseDown();
    }

    private void OnCollisionEnter(Collision collision)
    {
        grenade.OnImpact();
    }
}
