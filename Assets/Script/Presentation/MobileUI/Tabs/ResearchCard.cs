using System;
using InfiniteSupplyDungeon.Domain;
using InfiniteSupplyDungeon.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>연구소의 연구 카드 한 장(프리팹 ResearchCard). 행 하나를 그리고 [연구]를 누르면 <see cref="ResearchRequested"/>를 올린다.</summary>
    public sealed class ResearchCard : MonoBehaviour
    {
        [SerializeField] SkinImage icon;
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_Text description;
        [SerializeField] TMP_Text note;
        [SerializeField] GameObject costGroup;
        [SerializeField] SkinImage costIcon;
        [SerializeField] TMP_Text costText;
        [SerializeField] Button button;
        [SerializeField] TMP_Text buttonLabel;

        ResearchId id;
        bool wired;

        public event Action<ResearchId> ResearchRequested;

        public ResearchId Id => id;
        public Button Button => button;

        void Awake() => Wire();

        void Wire()
        {
            if (wired) return;
            wired = true;
            if (button != null) button.onClick.AddListener(() => ResearchRequested?.Invoke(id));
        }

        public void Set(ResearchRow row)
        {
            Wire();
            id = row.Id;
            if (icon != null) icon.SetKey(LabText.IconKey(row.Id));
            if (title != null) title.text = LabText.Title(row);

            bool done = !row.IsRepeatable && row.IsCompleted;
            string text = LabText.Description(row);
            if (row.IsLocked) text += "\n" + LabText.LockedHint;
            if (description != null) description.text = text;

            string extra = LabText.Note(row.Id);
            if (note != null)
            {
                note.gameObject.SetActive(extra != null);
                note.text = extra ?? "";
            }

            if (costGroup != null) costGroup.SetActive(!done);
            if (costText != null) costText.text = LabText.CostText(row.Cost);
            if (costIcon != null) costIcon.SetKey(SkinKeys.Icon(ItemId.ManaStone));

            if (buttonLabel != null) buttonLabel.text = done ? "완료됨" : "연구";
            if (button != null) button.interactable = row.CanResearch && !done;
        }
    }
}
