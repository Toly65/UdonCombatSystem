
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;
using VRC.SDK3.Components;

// Deposit zone on the belt's holster point: let go of any mag inside it and its rounds go into the belt's ammo
// inventory (by the mag's type) and the mag returns to its pool. The trigger collider is the zone, so size it there.
public class UCS_MagBeltTrigger : UdonSharpBehaviour
{
    [SerializeField] private UCS_MagBelt magBelt;
    private UCS_Mag readyMag; // the held mag the holster is lit for

    public void OnTriggerEnter(Collider other)
    {
        if (magBelt == null || other == null)
        {
            return;
        }

        // The collider will be a child of the mag prefab; always look in parents.
        UCS_Mag mag = other.GetComponentInParent<UCS_Mag>();

        // the belt's own preview mag sits in the zone; it isn't a deposit
        if (mag == null || magBelt.IsPreviewMag(mag) || mag.IsSocketed())
        {
            return;
        }

        VRC_Pickup pickup = mag.GetComponent<VRC_Pickup>();
        if (pickup == null)
        {
            pickup = mag.GetComponentInChildren<VRC_Pickup>();
        }

        if (pickup != null && pickup.IsHeld)
        {
            // Don't force a drop: mark the mag so letting go of it inside the zone deposits it.
            VRCPlayerApi local = Networking.LocalPlayer;
            if (pickup.currentPlayer == local)
            {
                mag.SetReturnToBelt(magBelt);
                readyMag = mag;
                VRC_Pickup.PickupHand hand = VRC_Pickup.PickupHand.None;
                if (local.GetPickupInHand(VRC_Pickup.PickupHand.Right) == pickup) hand = VRC_Pickup.PickupHand.Right;
                else if (local.GetPickupInHand(VRC_Pickup.PickupHand.Left) == pickup) hand = VRC_Pickup.PickupHand.Left;
                magBelt.ShowDepositReady(hand);
            }
            return;
        }

        // only deposit mags we own (a loose mag falling through someone else's belt isn't ours to take)
        if (Networking.IsOwner(mag.gameObject))
        {
            magBelt.ReturnMagToBelt(mag);
        }
    }

    public void OnTriggerExit(Collider other)
    {
        if (magBelt == null || other == null)
        {
            return;
        }

        // The collider will be a child of the mag prefab; always look in parents.
        UCS_Mag mag = other.GetComponentInParent<UCS_Mag>();

        if (mag == null)
        {
            return;
        }

        // Clear any return-to-belt marking so the mag won't be auto-returned when dropped.
        mag.ClearReturnToPool();
        if (mag == readyMag)
        {
            readyMag = null;
            magBelt.ClearDepositReady();
        }
    }
}
