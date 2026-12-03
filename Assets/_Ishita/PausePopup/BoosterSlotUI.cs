using System;
using DG.Tweening;
using MultiTechStudio.Cooking2D;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One booster card in the Pause popup.
///
///   has some   → shows how many ("x2"); tap to pick it, a green tick shows it is picked
///   has none   → shows a "+"; tap to buy it
///   running    → "Active", it is already helping in this level
///   most owned → a "Recommended" tag bobs above the card
/// </summary>
public class BoosterSlotUI : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image icon;
    [SerializeField] private Text nameText;

    [Header("Bottom badge")]
    [SerializeField] private GameObject countBadge;
    [SerializeField] private Text countText;
    [SerializeField] private GameObject plusBadge;

    [Header("States")]
    [SerializeField] private GameObject recommendedTag;
    [SerializeField] private GameObject pickedMark;
    [SerializeField] private GameObject activeTag;

    public BoosterType Type { get; private set; }
    public bool IsPicked { get; private set; }

    private Action<BoosterSlotUI> onTap;
    private Vector3 tagStartPos;
    private bool tagPosSaved;

    private void Awake()
    {
        if (button != null)
            button.onClick.AddListener(() => onTap?.Invoke(this));
    }

    public void Show(BoosterData data, bool recommended, bool picked, Action<BoosterSlotUI> tapped)
    {
        Type = data.booster;
        onTap = tapped;

        Sprite sprite = BoosterTexts.Icon(data);
        if (icon != null)
        {
            icon.sprite = sprite;
            icon.enabled = sprite != null;
            icon.preserveAspect = true;
        }
        if (nameText != null)
            nameText.text = BoosterTexts.Name(data.booster);

        bool running = data.isActive;
        bool owned = data.count > 0;

        SetActive(activeTag, running);
        SetActive(countBadge, !running && owned);
        SetActive(plusBadge, !running && !owned);
        if (countText != null)
            countText.text = "x" + data.count;

        SetPicked(picked && owned && !running, false);
        ShowRecommended(recommended && !running);
    }

    public void SetPicked(bool picked, bool animate = true)
    {
        IsPicked = picked;
        SetActive(pickedMark, picked);

        transform.DOKill();
        Vector3 size = Vector3.one * (picked ? 1.06f : 1f);
        if (!animate)
        {
            transform.localScale = size;
            return;
        }

        transform.DOScale(size, 0.18f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
        if (picked && pickedMark != null)
        {
            Transform mark = pickedMark.transform;
            mark.DOKill();
            mark.localScale = Vector3.zero;
            mark.DOScale(1f, 0.3f).SetEase(Ease.OutBack, 2f).SetUpdate(true).SetLink(pickedMark);
        }
    }

    /// <summary>"Recommended" floats gently up and down so the eye goes to it.</summary>
    private void ShowRecommended(bool show)
    {
        if (recommendedTag == null)
            return;

        Transform t = recommendedTag.transform;
        if (!tagPosSaved)
        {
            tagStartPos = t.localPosition;
            tagPosSaved = true;
        }
        t.DOKill();
        t.localPosition = tagStartPos;
        recommendedTag.SetActive(show);

        if (show)
            t.DOLocalMoveY(tagStartPos.y + 8f, 0.6f).SetEase(Ease.InOutSine)
             .SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(recommendedTag);
    }

    /// <summary>The card pops in, a little after the one before it.</summary>
    public void PlayAppear(float delay)
    {
        transform.DOKill();
        Vector3 size = transform.localScale;
        transform.localScale = Vector3.zero;
        transform.DOScale(size, 0.35f).SetDelay(delay).SetEase(Ease.OutBack)
                 .SetUpdate(true).SetLink(gameObject);
    }

    private static void SetActive(GameObject go, bool on)
    {
        if (go != null && go.activeSelf != on)
            go.SetActive(on);
    }
}
