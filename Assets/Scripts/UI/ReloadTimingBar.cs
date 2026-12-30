using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ReloadTimingBar : MonoBehaviour
{
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform sweetSpot;
    [SerializeField] private RectTransform marker;

    [SerializeField] private float sweepDuration = 1.2f;
    [SerializeField, Range(0f, 1f)] private float zoneCenter = 0.5f;
    [SerializeField, Range(0f, 1f)] private float zoneWidth = 0.15f;
    [SerializeField] private float resultHold = 0.15f;   // brief pause so you see where you hit

    [SerializeField] private Color hitColor = new Color(0.3f, 0.9f, 0.3f);
    [SerializeField] private Color missColor = new Color(0.9f, 0.2f, 0.2f);

    private Image _zoneImage;
    private Color _zoneColor;

    private void Awake()
    {
        canvasGroup.alpha = 0f;
        _zoneImage = sweetSpot.GetComponent<Image>();
        _zoneColor = _zoneImage.color;
        SetZone();
    }

    public IEnumerator Run(InputAction pressAction, Action<bool> onResult, float duration = 0f, Func<bool> cancel = null)
    {
        float sweep = duration > 0f ? duration : sweepDuration;

        SetZone();
        SetMarker(0f);
        canvasGroup.alpha = 1f;

        bool hit = false;
        float t = 0f;
        while (t < 1f)
        {
            if (cancel != null && cancel())
            {
                canvasGroup.alpha = 0f;
                yield break;
            }

            t += Time.deltaTime / sweep;
            SetMarker(Mathf.Clamp01(t));

            if (pressAction.WasPressedThisFrame())
            {
                hit = Mathf.Abs(t - zoneCenter) <= zoneWidth * 0.5f;
                break;
            }
            yield return null;
        }

        _zoneImage.color = hit ? hitColor : missColor;
        onResult(hit);
        yield return new WaitForSeconds(resultHold);
        canvasGroup.alpha = 0f;
        _zoneImage.color = _zoneColor;
    }

    private void SetZone()
    {
        float half = zoneWidth * 0.5f;
        sweetSpot.anchorMin = new Vector2(zoneCenter - half, sweetSpot.anchorMin.y);
        sweetSpot.anchorMax = new Vector2(zoneCenter + half, sweetSpot.anchorMax.y);
        sweetSpot.sizeDelta = new Vector2(0f, sweetSpot.sizeDelta.y);
        sweetSpot.anchoredPosition = new Vector2(0f, sweetSpot.anchoredPosition.y);
    }

    private void SetMarker(float progress)
    {
        marker.anchorMin = new Vector2(progress, marker.anchorMin.y);
        marker.anchorMax = new Vector2(progress, marker.anchorMax.y);
        marker.anchoredPosition = new Vector2(0f, marker.anchoredPosition.y);
    }
}