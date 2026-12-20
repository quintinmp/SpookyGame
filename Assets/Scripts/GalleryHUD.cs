using System.Collections;
using TMPro;
using UnityEngine;

public class GalleryHUD : MonoBehaviour
{
    [SerializeField] private GameObject panel;      // child holding all the texts, hidden when idle
    [SerializeField] private TMP_Text stageText;    // "Stage 1"
    [SerializeField] private TMP_Text timerText;    // "0:24"
    [SerializeField] private TMP_Text scoreText;    // "12 / 20"
    [SerializeField] private TMP_Text bigText;      // 3, 2, 1, GO!, results
    [SerializeField] private TMP_Text subText;      // tokens, unlocks

    [Header("Look")]
    [SerializeField] private float lowTimeWarning = 5f;
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color warnColor = new Color(1f, 0.3f, 0.3f);
    [SerializeField] private Color metColor = new Color(0.4f, 1f, 0.4f);
    [SerializeField] private float resultHold = 3f;

    private int _needed;
    private Coroutine _clear;

    private void Awake() => panel.SetActive(false);

    public void ShowStage(int stage, int needed, float roundTime)
    {
        StopClear();
        panel.SetActive(true);
        _needed = needed;
        Set(stageText, $"Stage {stage}");
        Set(bigText, "");
        Set(subText, "");
        SetScore(0);

        if (timerText != null)
        {
            timerText.gameObject.SetActive(roundTime > 0f);
            SetTimer(roundTime);
        }
    }

    public void SetBig(string text)
    {
        StopClear();
        Set(bigText, text);
    }

    public void Flash(string text, float duration)
    {
        SetBig(text);
        _clear = StartCoroutine(ClearAfter(duration, false));
    }

    public void SetTimer(float seconds)
    {
        if (timerText == null) return;
        int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
        timerText.text = $"{s / 60}:{s % 60:00}";
        timerText.color = seconds <= lowTimeWarning ? warnColor : normalColor;
    }

    public void SetScore(int score)
    {
        if (scoreText == null) return;
        scoreText.text = $"{score} / {_needed}";
        scoreText.color = score >= _needed ? metColor : normalColor;
    }

    public void ShowResult(string big, string sub)
    {
        SetBig(big);
        Set(subText, sub);
        _clear = StartCoroutine(ClearAfter(resultHold, true));
    }

    private IEnumerator ClearAfter(float delay, bool hidePanel)
    {
        yield return new WaitForSeconds(delay);
        Set(bigText, "");
        if (hidePanel) panel.SetActive(false);
        _clear = null;
    }

    private void StopClear()
    {
        if (_clear == null) return;
        StopCoroutine(_clear);
        _clear = null;
    }

    private static void Set(TMP_Text t, string s)
    {
        if (t != null) t.text = s;
    }
}