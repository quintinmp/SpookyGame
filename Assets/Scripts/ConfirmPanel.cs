using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Shared Yes/No dialog. Callers pass the message and what Yes/No do.
public class ConfirmDialog : MonoBehaviour
{
    public static ConfirmDialog Instance { get; private set; }

    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private Button yesButton;
    [SerializeField] private Button noButton;

    private Action onYes;
    private Action onNo;

    public bool IsOpen => panel.activeSelf;

    void Awake()
    {
        Instance = this;
        panel.SetActive(false);
        yesButton.onClick.AddListener(() => Finish(true));
        noButton.onClick.AddListener(() => Finish(false));
    }

    public void Show(string message, Action yes, Action no = null)
    {
        messageText.text = message;
        onYes = yes;
        onNo = no;
        panel.SetActive(true);

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(noButton.gameObject);   // safe default
    }

    // Same as pressing No (used for Cancel / Esc)
    public void Cancel() => Finish(false);

    void Finish(bool yes)
    {
        panel.SetActive(false);
        Action callback = yes ? onYes : onNo;
        onYes = null;
        onNo = null;
        callback?.Invoke();
    }
}