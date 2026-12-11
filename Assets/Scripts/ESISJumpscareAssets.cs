using UnityEngine;

// Resources asset; stores references to the imported clips and the existing model avatars.
public sealed class ESISJumpscareAssets : ScriptableObject
{
    public AnimationClip groundClip;
    public Avatar groundAvatar;
    public AnimationClip upperClip;
    public Avatar upperAvatar;
    [Min(0f)] public float clipStartSeconds = 0f;
    [Range(.25f, 5f)] public float clipSpeed = 2.5f;
}
