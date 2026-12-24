using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ScreenFade : MonoBehaviour
{
    public static ScreenFade Instance { get; private set; }

    [SerializeField] private Image fadeImage;
    [Tooltip("<1 = rushes through the faint part and lingers near black (good for dark scenes), 1 = linear, >1 = the opposite")]
    [SerializeField, Range(0.2f, 3f)] private float curve = 0.5f;
    [SerializeField] private TMP_Text loadingText;

    public bool IsFading { get; private set; }
    public bool IsBlack => fadeImage.color.a >= 0.99f;
    public bool IsClear => fadeImage.color.a <= 0f;

    void Awake()
    {
        Instance = this;
        ShowLoading(false);
    }

    public void ShowLoading(bool show)
    {
        if (loadingText != null) loadingText.enabled = show;
    }

    public IEnumerator FadeIn(float duration) => Fade(1f, 0f, duration);
    public IEnumerator FadeOut(float duration) => Fade(0f, 1f, duration);

    private IEnumerator Fade(float from, float to, float duration)
    {
        IsFading = true;
        float elapsed = 0f;
        Color c = fadeImage.color;
        bool toBlack = to > from;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            // darkness from 0 (clear) to 1 (black); fade in plays fade out backwards
            float d = toBlack ? Mathf.Pow(t, curve) : Mathf.Pow(1f - t, curve);
            c.a = Mathf.Lerp(Mathf.Min(from, to), Mathf.Max(from, to), d);
            fadeImage.color = c;
            yield return null;
        }

        c.a = to;
        fadeImage.color = c;
        IsFading = false;
    }

    public void SetAlpha(float alpha)
    {
        Color c = fadeImage.color;
        c.a = alpha;
        fadeImage.color = c;
    }
}