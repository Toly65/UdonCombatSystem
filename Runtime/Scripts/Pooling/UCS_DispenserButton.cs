using UdonSharp;
using UnityEngine;

// Interact target for a dispenser (UCS_PoolDispenser or UCS_AmmoDispenser): sits on a Button child (needs a
// collider) and forwards the press as eventName (defaults to _Dispense; use _ReleaseGun for a dock release button).
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class UCS_DispenserButton : UdonSharpBehaviour
{
    [SerializeField] private UdonSharpBehaviour dispenser;
    [SerializeField] private string eventName = "_Dispense";

    public override void Interact()
    {
        if (dispenser != null && !string.IsNullOrEmpty(eventName)) dispenser.SendCustomEvent(eventName);
    }
}
