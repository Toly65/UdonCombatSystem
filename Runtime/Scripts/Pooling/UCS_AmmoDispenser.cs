using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.Udon;

// H3VR / Alyx-style ammo station: drop a gun into (or hold it in) the Zone and the station reads which mag it takes.
// When Dock Slot Point is assigned, a dropped gun snaps into a vertical slot at the player's own height (clamped to
// the slot range so short and tall avatars both work) until grabbed back out or released with _ReleaseGun.
// Pressing _Dispense pops out a full mag on VR, or directly banks a full mag into UCS_AmmoInventory on desktop.
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class UCS_AmmoDispenser : UdonSharpBehaviour
{
    [Tooltip("Trigger box the gun goes in. Make it tall if using the vertical dock slot so any player height reaches it.")]
    [SerializeField] private BoxCollider zone;
    [Tooltip("Where mags appear. Its forward is the pop-out direction.")]
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private float popSpeed = 0.1f;
    [SerializeField] private TMPro.TextMeshProUGUI label;
    [SerializeField] private string emptyText = "Place gun";
    [SerializeField] private string noMagText = "No mag for this gun";
    [SerializeField] private string poolEmptyText = "Out of mags, drop some back";
    [SerializeField] private AudioSource dispenseAudio;
    [SerializeField] private float pollSeconds = 0.25f;

    [Header("Vertical Gun Dock (Optional)")]
    [Tooltip("Center & facing of the vertical dock slot. If set, dropping a gun in Zone snaps it here at the player's height.")]
    [SerializeField] private Transform dockSlotPoint;
    [Tooltip("Lowest Y offset from Dock Slot Point where a gun can snap (for shorter avatars).")]
    [SerializeField] private float dockMinHeightOffset = -0.45f;
    [Tooltip("Highest Y offset from Dock Slot Point where a gun can snap (for taller avatars).")]
    [SerializeField] private float dockMaxHeightOffset = 0.45f;
    [Tooltip("Forward speed given to the gun when _ReleaseGun is pressed.")]
    [SerializeField] private float releasePopSpeed = 0.4f;
    [Tooltip("Seconds before a released gun can snap back into the dock.")]
    [SerializeField] private float releaseCooldownSeconds = 1.0f;
    [SerializeField] private AudioSource dockAudio;

    [Header("Desktop Convenience")]
    [Tooltip("On desktop, pressing Dispense banks a full mag directly into UCS_AmmoInventory instead of spawning a loose mag.")]
    [SerializeField] private bool directBankOnDesktop = true;

    private UCS_ComplexGun currentGun;
    private UCS_ComplexGun dockedGun;
    private Vector3 dockedPosition;
    private Quaternion dockedRotation;
    private float releaseCooldownUntil;
    private UCS_MagPool shownPool;
    private bool shownAny = true;

    private void Start()
    {
        ShowPool(null, false);
        SendCustomEventDelayedSeconds(nameof(_Poll), pollSeconds);
    }

    // ponytail: overlap poll at 4 Hz instead of trigger enter/exit, which a gun's many colliders would fire many times over
    public void _Poll()
    {
        UpdateDockedGun();

        currentGun = dockedGun != null ? dockedGun : FindGunInZone();
        if (dockedGun == null && currentGun != null && dockSlotPoint != null && Time.time >= releaseCooldownUntil)
        {
            TryDockGun(currentGun);
        }

        UCS_MagPool pool = currentGun != null ? currentGun.GetRequiredMagPool() : null;
        if (pool != shownPool || (currentGun != null) != shownAny) ShowPool(pool, currentGun != null);
        SendCustomEventDelayedSeconds(nameof(_Poll), pollSeconds);
    }

    private void UpdateDockedGun()
    {
        if (dockedGun == null) return;

        VRC_Pickup pickup = dockedGun.GetGunPickup();
        if (pickup == null || pickup.IsHeld)
        {
            // Player grabbed the gun straight out of the dock; release our hold on it.
            dockedGun = null;
            releaseCooldownUntil = Time.time + releaseCooldownSeconds;
            return;
        }

        if (Networking.IsOwner(pickup.gameObject))
        {
            SetGunPhysicsLocked(pickup.gameObject, true);
            pickup.transform.SetPositionAndRotation(dockedPosition, dockedRotation);
        }
    }

    private void TryDockGun(UCS_ComplexGun gun)
    {
        if (gun == null || dockSlotPoint == null) return;
        VRC_Pickup pickup = gun.GetGunPickup();
        if (pickup == null || pickup.IsHeld) return;
        if (!Networking.IsOwner(pickup.gameObject)) return;

        float minY = dockSlotPoint.position.y + Mathf.Min(dockMinHeightOffset, dockMaxHeightOffset);
        float maxY = dockSlotPoint.position.y + Mathf.Max(dockMinHeightOffset, dockMaxHeightOffset);
        float clampedY = Mathf.Clamp(pickup.transform.position.y, minY, maxY);

        dockedPosition = new Vector3(dockSlotPoint.position.x, clampedY, dockSlotPoint.position.z);
        dockedRotation = dockSlotPoint.rotation;
        dockedGun = gun;

        SetGunPhysicsLocked(pickup.gameObject, true);
        pickup.transform.SetPositionAndRotation(dockedPosition, dockedRotation);
        Rigidbody rb = pickup.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.position = dockedPosition;
            rb.rotation = dockedRotation;
        }

        if (dockAudio != null) dockAudio.Play();
    }

    private void SetGunPhysicsLocked(GameObject gunObj, bool locked)
    {
        if (gunObj == null) return;
        VRCObjectSync sync = gunObj.GetComponent<VRCObjectSync>();
        if (sync != null)
        {
            sync.SetGravity(!locked);
            sync.SetKinematic(locked);
        }
        else
        {
            Rigidbody rb = gunObj.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.useGravity = !locked;
                rb.isKinematic = locked;
            }
        }
    }

    // Called by a UCS_DispenserButton with eventName = "_ReleaseGun".
    public void _ReleaseGun()
    {
        if (dockedGun == null) return;

        VRC_Pickup pickup = dockedGun.GetGunPickup();
        dockedGun = null;
        releaseCooldownUntil = Time.time + releaseCooldownSeconds;

        if (pickup == null) return;
        if (!Networking.IsOwner(pickup.gameObject)) Networking.SetOwner(Networking.LocalPlayer, pickup.gameObject);

        SetGunPhysicsLocked(pickup.gameObject, false);
        Rigidbody rb = pickup.GetComponent<Rigidbody>();
        if (rb != null && dockSlotPoint != null)
        {
            rb.velocity = dockSlotPoint.forward * releasePopSpeed;
            rb.angularVelocity = Vector3.zero;
        }

        if (dockAudio != null) dockAudio.Play();
    }

    private UCS_ComplexGun FindGunInZone()
    {
        if (zone == null) return null;
        Transform t = zone.transform;
        Vector3 half = Vector3.Scale(zone.size, t.lossyScale) * 0.5f;
        half = new Vector3(Mathf.Abs(half.x), Mathf.Abs(half.y), Mathf.Abs(half.z));
        Collider[] hits = Physics.OverlapBox(t.TransformPoint(zone.center), half, t.rotation, -1, QueryTriggerInteraction.Collide);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null) continue;
            UCS_ComplexGun gun = hits[i].GetComponentInParent<UCS_ComplexGun>();
            if (gun != null) return gun;
        }
        return null;
    }

    private void ShowPool(UCS_MagPool pool, bool anyGun)
    {
        shownPool = pool;
        shownAny = anyGun;
        if (label == null) return;
        if (!anyGun) label.text = emptyText;
        else if (pool == null) label.text = noMagText;
        else label.text = pool.GetMagTypeId() + "\n" + pool.GetMaxAmmo().ToString() + " rds";
    }

    // Called by UCS_DispenserButton.
    public void _Dispense()
    {
        UCS_ComplexGun gun = dockedGun != null ? dockedGun : currentGun;
        UCS_MagPool pool = gun != null ? gun.GetRequiredMagPool() : null;
        if (pool == null) return;

        VRCPlayerApi local = Networking.LocalPlayer;
        UCS_AmmoInventory inv = pool.GetAmmoInventory();
        if (directBankOnDesktop && Utilities.IsValid(local) && !local.IsUserInVR() && inv != null)
        {
            string typeId = pool.GetResolvedAmmoInventoryTypeId();
            int added = pool.GetMaxAmmo();
            inv.AddAmmo(typeId, added);
            if (label != null) label.text = "+" + added.ToString() + " " + typeId + "\n(" + inv.GetAmmoCount(typeId).ToString() + " rds)";
            shownPool = null; // next poll restores the default readout
            if (dispenseAudio != null) dispenseAudio.Play();
            return;
        }

        if (spawnPoint == null) return;

        GameObject magObject = pool.AcquireFullMag(Networking.LocalPlayer);
        UCS_Mag mag = magObject != null ? magObject.GetComponent<UCS_Mag>() : null;
        if (mag == null && magObject != null) mag = magObject.GetComponentInChildren<UCS_Mag>(true);
        if (mag == null)
        {
            if (label != null) label.text = poolEmptyText;
            shownPool = null; // the next poll restores the type readout
            return;
        }

        // same loose-mag state the belt sets up for its preview, but free to fall
        mag.ClearSocket();
        mag.ClearReturnToPool();
        mag.SetHeld(false);
        mag.SetSocketed(false);
        mag.SetWorldVisible(true);
        mag.SetPickupRootActive(true);
        mag.SetPickupVisualVisible(true);

        Transform pickupRoot = mag.GetPickupRootTransform();
        if (pickupRoot != null) pickupRoot.SetPositionAndRotation(spawnPoint.position, spawnPoint.rotation);
        mag.SetPickupUseGravity(true);
        mag.SetPickupKinematic(false);
        Rigidbody rb = mag.GetPickupRigidbody();
        if (rb != null)
        {
            // an interpolated rigidbody overwrites a transform-only teleport on the next physics step
            rb.position = spawnPoint.position;
            rb.rotation = spawnPoint.rotation;
            rb.velocity = spawnPoint.forward * popSpeed;
            rb.angularVelocity = Vector3.zero;
        }

        // ponytail: no despawn timer until it's been picked up (the mag's own drop timer takes over from there), so mags
        // waiting on the tray stay put; an over-eager presser runs the pool dry and gets poolEmptyText
        if (dispenseAudio != null) dispenseAudio.Play();
    }
}
