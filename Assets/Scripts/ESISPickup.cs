using UnityEngine;

// One collectible. Its collider can be a trigger so it never obstructs the player.
[DisallowMultipleComponent]
public sealed class ESISPickup : MonoBehaviour
{
    public enum Kind { Battery, Key, Note, Fuse }
    [SerializeField] private Kind kind = Kind.Battery;
    [SerializeField] private string itemId = "battery";
    [SerializeField] private string displayName = "Pila";
    [SerializeField, TextArea] private string description = "Recupera un 25 % de la linterna.";
    private bool collected;
    public Kind ItemKind => kind;
    public string ItemId => kind == Kind.Battery ? "battery" : kind == Kind.Fuse ? "fuse" : itemId;
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? kind.ToString() : displayName;
    public string Description => description;
    public bool Available => !collected && isActiveAndEnabled;

    public bool Collect(ESISInventory inventory)
    {
        if (!Available || inventory == null || !inventory.TryAdd(this)) return false;
        collected = true;
        gameObject.SetActive(false);
        return true;
    }
}
