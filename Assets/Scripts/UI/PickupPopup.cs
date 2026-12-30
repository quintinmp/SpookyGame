using System.Collections.Generic;
using TMPro;
using UnityEngine;

// "Picked up X" lines that stack, hold, then fade
public class PickupPopup : MonoBehaviour
{
    public static PickupPopup Instance { get; private set; }

    [SerializeField] private CanvasGroup group;          // whole popup area, hidden in menus
    [SerializeField] private RectTransform container;    // has a Vertical Layout Group
    [SerializeField] private TMP_Text linePrefab;

    [SerializeField] private float holdTime = 2f;
    [SerializeField] private float fadeTime = 0.5f;
    [SerializeField] private int maxLines = 4;

    private class Line
    {
        public TMP_Text text;
        public CanvasGroup canvasGroup;
        public float age;
    }

    private readonly List<Line> lines = new List<Line>();

    void Awake() => Instance = this;

    public void Show(string message)
    {
        TMP_Text text = Instantiate(linePrefab, container);
        text.text = message;

        CanvasGroup cg = text.GetComponent<CanvasGroup>();
        if (cg == null) cg = text.gameObject.AddComponent<CanvasGroup>();

        lines.Add(new Line { text = text, canvasGroup = cg });

        while (lines.Count > maxLines) RemoveAt(0);   // drop the oldest
    }

    void Update()
    {
        group.alpha = MenuState.AnyOpen ? 0f : 1f;

        for (int i = lines.Count - 1; i >= 0; i--)
        {
            Line line = lines[i];
            line.age += Time.deltaTime;   // pauses with the game

            if (line.age >= holdTime + fadeTime)
            {
                RemoveAt(i);
                continue;
            }

            line.canvasGroup.alpha = line.age < holdTime
                ? 1f
                : 1f - (line.age - holdTime) / fadeTime;
        }
    }

    void RemoveAt(int index)
    {
        Destroy(lines[index].text.gameObject);
        lines.RemoveAt(index);
    }
}