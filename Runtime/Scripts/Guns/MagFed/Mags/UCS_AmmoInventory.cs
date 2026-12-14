
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

public class UCS_AmmoInventory : UdonSharpBehaviour
{
    // Reported count while unlimited. Large enough to never run dry, small enough to display.
    public const int UnlimitedAmmoCount = 9999;

    [SerializeField] private string[] ammoTypeIds;

    [SerializeField] private int[] ammoCounts;
    [SerializeField] private bool[] ammoCountsDirty;

    [Header("Testing")]
    [Tooltip("Bypass the inventory: every type reports plenty of ammo and nothing is consumed. Local to this player.")]
    [SerializeField] private bool unlimitedAmmo;
    [Tooltip("Desktop hotkey that toggles unlimited ammo. None disables the hotkey.")]
    [SerializeField] private KeyCode unlimitedAmmoToggleKey = KeyCode.None;
    [Tooltip("Rounds per type written by the inspector's 'Prefill From Scene Mag Pools' button, as a number of full mags.")]
    [SerializeField, Min(0)] private int prefillMagsPerType = 5;

    private bool inventoryDirty;
    private int dirtyVersion;
    private int lastDirtyTypeIndex = -1;

    private string[] startingTypeIds;
    private int[] startingCounts;

    private void Start()
    {
        EnsureStorage();
        CaptureStartingAmmo();
    }

    private void Update()
    {
        if (unlimitedAmmoToggleKey != KeyCode.None && Input.GetKeyDown(unlimitedAmmoToggleKey))
        {
            _ToggleUnlimitedAmmo();
        }
    }

    private void CaptureStartingAmmo()
    {
        int count = ammoTypeIds != null ? ammoTypeIds.Length : 0;
        startingTypeIds = new string[count];
        startingCounts = new int[count];
        for (int i = 0; i < count; i++)
        {
            startingTypeIds[i] = ammoTypeIds[i];
            startingCounts[i] = ammoCounts[i];
        }
    }

    public bool IsUnlimitedAmmo()
    {
        return unlimitedAmmo;
    }

    public void SetUnlimitedAmmo(bool value)
    {
        if (unlimitedAmmo == value)
        {
            return;
        }

        unlimitedAmmo = value;
        MarkAllDirty();
    }

    // Event names for UI Buttons / SendCustomEvent.
    public void _ToggleUnlimitedAmmo() { SetUnlimitedAmmo(!unlimitedAmmo); }
    public void _EnableUnlimitedAmmo() { SetUnlimitedAmmo(true); }
    public void _DisableUnlimitedAmmo() { SetUnlimitedAmmo(false); }

    // Restores every type to the counts the inventory had at Start.
    public void _ResetToStartingAmmo()
    {
        if (startingTypeIds == null)
        {
            return;
        }

        EnsureStorage();
        for (int i = 0; i < ammoCounts.Length; i++)
        {
            ammoCounts[i] = 0;
        }

        for (int i = 0; i < startingTypeIds.Length; i++)
        {
            int index = EnsureTypeSlot(startingTypeIds[i]);
            if (index >= 0)
            {
                ammoCounts[index] = startingCounts[i];
            }
        }

        MarkAllDirty();
    }

    private void MarkAllDirty()
    {
        EnsureStorage();
        for (int i = 0; i < ammoCountsDirty.Length; i++)
        {
            ammoCountsDirty[i] = true;
        }

        inventoryDirty = true;
        dirtyVersion++;
        lastDirtyTypeIndex = -1;
    }

    private void EnsureStorage()
    {
        int count = ammoTypeIds != null ? ammoTypeIds.Length : 0;

        if (ammoCounts == null || ammoCounts.Length != count)
        {
            int[] newCounts = new int[count];
            if (ammoCounts != null)
            {
                int copyCount = Mathf.Min(ammoCounts.Length, newCounts.Length);
                for (int i = 0; i < copyCount; i++)
                {
                    newCounts[i] = ammoCounts[i];
                }
            }
            ammoCounts = newCounts;
        }

        if (ammoCountsDirty == null || ammoCountsDirty.Length != count)
        {
            bool[] newDirty = new bool[count];
            if (ammoCountsDirty != null)
            {
                int copyCount = Mathf.Min(ammoCountsDirty.Length, newDirty.Length);
                for (int i = 0; i < copyCount; i++)
                {
                    newDirty[i] = ammoCountsDirty[i];
                }
            }
            ammoCountsDirty = newDirty;
        }
    }

    private int FindTypeIndex(string ammoTypeId)
    {
        EnsureStorage();

        if (string.IsNullOrEmpty(ammoTypeId))
        {
            return -1;
        }

        if (ammoTypeIds == null)
        {
            return -1;
        }

        for (int i = 0; i < ammoTypeIds.Length; i++)
        {
            if (ammoTypeIds[i] == ammoTypeId)
            {
                return i;
            }
        }

        return -1;
    }

    private int EnsureTypeSlot(string ammoTypeId)
    {
        EnsureStorage();

        int existingIndex = FindTypeIndex(ammoTypeId);
        if (existingIndex >= 0)
        {
            return existingIndex;
        }

        if (string.IsNullOrEmpty(ammoTypeId))
        {
            return -1;
        }

        int oldLength = ammoTypeIds != null ? ammoTypeIds.Length : 0;
        string[] newIds = new string[oldLength + 1];
        int[] newCounts = new int[oldLength + 1];
        bool[] newDirty = new bool[oldLength + 1];

        for (int i = 0; i < oldLength; i++)
        {
            newIds[i] = ammoTypeIds[i];
            if (ammoCounts != null && i < ammoCounts.Length)
            {
                newCounts[i] = ammoCounts[i];
            }
            if (ammoCountsDirty != null && i < ammoCountsDirty.Length)
            {
                newDirty[i] = ammoCountsDirty[i];
            }
        }

        newIds[oldLength] = ammoTypeId;
        ammoTypeIds = newIds;
        ammoCounts = newCounts;
        ammoCountsDirty = newDirty;
        return oldLength;
    }

    public int GetAmmoCount(string ammoTypeId)
    {
        if (unlimitedAmmo && !string.IsNullOrEmpty(ammoTypeId))
        {
            return UnlimitedAmmoCount;
        }

        int index = FindTypeIndex(ammoTypeId);
        return index >= 0 ? ammoCounts[index] : 0;
    }

    public void SetAmmoCount(string ammoTypeId, int count)
    {
        int index = EnsureTypeSlot(ammoTypeId);
        if (index < 0)
        {
            return;
        }

        ammoCounts[index] = Mathf.Max(0, count);
        MarkAmmoCountDirty(ammoTypeId);
    }

    public void AddAmmo(string ammoTypeId, int amount)
    {
        // While unlimited, returned rounds are dropped so turning it off restores the real counts.
        if (unlimitedAmmo)
        {
            return;
        }

        int index = EnsureTypeSlot(ammoTypeId);
        if (index < 0 || amount <= 0)
        {
            return;
        }

        ammoCounts[index] += amount;
        MarkAmmoCountDirty(ammoTypeId);
    }

    public bool ConsumeAmmo(string ammoTypeId, int amount)
    {
        if (unlimitedAmmo)
        {
            return amount > 0 && !string.IsNullOrEmpty(ammoTypeId);
        }

        int index = FindTypeIndex(ammoTypeId);
        if (index < 0 || amount <= 0)
        {
            return false;
        }

        if (ammoCounts[index] < amount)
        {
            return false;
        }

        ammoCounts[index] -= amount;
        MarkAmmoCountDirty(ammoTypeId);
        return true;
    }

    public void MarkAmmoCountDirty(string ammoTypeId)
    {
        int index = EnsureTypeSlot(ammoTypeId);
        if (index < 0)
        {
            return;
        }

        ammoCountsDirty[index] = true;
        inventoryDirty = true;
        dirtyVersion++;
        lastDirtyTypeIndex = index;
    }

    public bool IsAmmoCountDirty(string ammoTypeId)
    {
        int index = FindTypeIndex(ammoTypeId);
        return index >= 0 && ammoCountsDirty[index];
    }

    public bool IsInventoryDirty()
    {
        return inventoryDirty;
    }

    public int GetDirtyVersion()
    {
        return dirtyVersion;
    }

    public int GetLastDirtyTypeIndex()
    {
        return lastDirtyTypeIndex;
    }

    public void ClearDirtyFlags()
    {
        EnsureStorage();

        for (int i = 0; i < ammoCountsDirty.Length; i++)
        {
            ammoCountsDirty[i] = false;
        }

        inventoryDirty = false;
        lastDirtyTypeIndex = -1;
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(UCS_AmmoInventory), true)]
public class UCS_AmmoInventoryEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawPropertiesExcluding(serializedObject, "m_Script", "ammoCountsDirty");
        serializedObject.ApplyModifiedProperties();

        UCS_AmmoInventory inventory = (UCS_AmmoInventory)target;

        EditorGUILayout.Space();
        if (GUILayout.Button("Prefill From Scene Mag Pools"))
        {
            Prefill(inventory);
        }

        if (Application.isPlaying)
        {
            string label = inventory.IsUnlimitedAmmo() ? "Disable Unlimited Ammo" : "Enable Unlimited Ammo";
            if (GUILayout.Button(label))
            {
                inventory.SetUnlimitedAmmo(!inventory.IsUnlimitedAmmo());
            }
            if (GUILayout.Button("Reset To Starting Ammo"))
            {
                inventory._ResetToStartingAmmo();
            }
        }
    }

    // Writes one entry per ammo type used by scene mag pools that point at this inventory.
    private void Prefill(UCS_AmmoInventory inventory)
    {
        int magsPerType = Mathf.Max(0, serializedObject.FindProperty("prefillMagsPerType").intValue);
        UCS_MagPool[] pools = Object.FindObjectsOfType<UCS_MagPool>(true);

        SerializedProperty ids = serializedObject.FindProperty("ammoTypeIds");
        SerializedProperty counts = serializedObject.FindProperty("ammoCounts");
        SerializedProperty dirty = serializedObject.FindProperty("ammoCountsDirty");

        int added = 0;
        System.Collections.Generic.HashSet<string> written = new System.Collections.Generic.HashSet<string>();
        for (int p = 0; p < pools.Length; p++)
        {
            UCS_MagPool pool = pools[p];
            if (pool == null || pool.GetAmmoInventory() != inventory) continue;

            string typeId = pool.GetResolvedAmmoInventoryTypeId();
            if (string.IsNullOrEmpty(typeId)) continue;
            int rounds = magsPerType * pool.GetMaxAmmo();

            int index = -1;
            for (int i = 0; i < ids.arraySize; i++)
            {
                if (ids.GetArrayElementAtIndex(i).stringValue == typeId) { index = i; break; }
            }

            if (index < 0)
            {
                index = ids.arraySize;
                ids.arraySize = index + 1;
                ids.GetArrayElementAtIndex(index).stringValue = typeId;
            }

            if (counts.arraySize < ids.arraySize) counts.arraySize = ids.arraySize;
            // Pools sharing a type keep the largest fill; older values are overwritten.
            SerializedProperty countProp = counts.GetArrayElementAtIndex(index);
            if (written.Add(typeId) || rounds > countProp.intValue)
            {
                countProp.intValue = rounds;
            }
            added++;
        }

        if (dirty.arraySize != ids.arraySize) dirty.arraySize = ids.arraySize;

        serializedObject.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(inventory.gameObject.scene);
        Debug.Log("[UCS_AmmoInventory] Prefilled " + added + " mag pool(s) at " + magsPerType + " mags per type.", inventory);
    }
}
#endif
