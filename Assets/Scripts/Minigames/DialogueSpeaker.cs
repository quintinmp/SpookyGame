using UnityEngine;

public class DialogueSpeaker : MonoBehaviour
{
    [SerializeField] private Transform lookTarget;   // empty on the head
    [SerializeField] private NPCAnimator npc;        // optional
    [SerializeField] private AudioClip voice;        // empty = the clip on DialogueBox's Voice Source
    [SerializeField] private float voicePitch = 1f;
    [SerializeField] private DialogueSpeaker[] audience;   // others who watch when this one runs the conversation

    private AnimatronicLook _look;

    public DialogueSpeaker[] Audience => audience;

    private void Awake() => _look = GetComponentInChildren<AnimatronicLook>();

    public void LookAt(Transform t)
    {
        if (_look != null) _look.SetTarget(t);
    }

    public Transform LookTarget => lookTarget;
    public NPCAnimator Npc => npc;
    public AudioClip Voice => voice;
    public float VoicePitch => voicePitch;
}