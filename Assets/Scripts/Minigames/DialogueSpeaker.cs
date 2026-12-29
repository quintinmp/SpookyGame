using UnityEngine;

public class DialogueSpeaker : MonoBehaviour
{
    [SerializeField] private Transform lookTarget;   // empty on the head
    [SerializeField] private NPCAnimator npc;        // optional
    [SerializeField] private AudioClip voice;        // empty = the clip on DialogueBox's Voice Source
    [SerializeField] private float voicePitch = 1f;

    public Transform LookTarget => lookTarget;
    public NPCAnimator Npc => npc;
    public AudioClip Voice => voice;
    public float VoicePitch => voicePitch;
}