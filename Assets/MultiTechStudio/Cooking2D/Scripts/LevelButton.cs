using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MultiTechStudio.Cooking2D
{
    public class LevelButton : MonoBehaviour
    {
        [SerializeField]
        private Text levelTxt;
        [SerializeField]
        private Button levelBtn;
        public GameObject[] stars;
        public GameObject keyImg;
        public bool[] isLevelDone;
        public int[] levelNo;

        public RewardType rewardType;
        public int levelNoDone;
        private void OnEnable()
        {
            // Levels popup opened: if the key of this (won) level is still waiting, it flies to the lockObj now.
            KeyCollectFx.OnLevelButtonShown(this);
        }

        // Start is called before the first frame update
        void Start()
        {

        }

        // Update is called once per frame
        void Update()
        {

        }

        public void BtnOpenLevelSelUi()
        {
            AudioManager.Instance.MakeVibrate(VibrationType.Low);

            BoosterManager.instance.SetBoosterUi();
            // for test comment Ishita
            if (levelNoDone >= isLevelDone.Length)
            {
                LevelManager.Instance.OpenLevelCompleteUi();
                return;
            }

            // In the truck popup the level is only picked: its rewards and goals show beside it, Play starts it.
            TruckLevelsPopup popup = GetComponentInParent<TruckLevelsPopup>();
            if (popup != null)
            {
                popup.SelectLevel(this);
                return;
            }
            LevelManager.Instance.OpenLevelSelectUi(this);
        }

        /// <summary>The player can open this level (it is unlocked).</summary>
        public bool IsOpen => levelBtn != null && levelBtn.interactable;

        /// <summary>All 3 levels of this button are won.</summary>
        public bool IsFinished => isLevelDone != null && isLevelDone.Length > 0 && levelNoDone >= isLevelDone.Length;

        public void SetData(int _no, int _levelNo, bool _isInteractable = false, RewardType _rewardType = RewardType.Diamond)
        {
            // Debug.Log(_isInteractable);
            rewardType = _rewardType;
            levelTxt.text = (_levelNo + 1).ToString("00");
            levelBtn.interactable = _isInteractable;
            levelNoDone = _no;
              // levelNoDone = 0;//Need to change harshit

            isLevelDone = new bool[3];
            levelNo = new int[3];
            for (int i = 0; i < _no; i++)
            {
                isLevelDone[i] = true;
            }
            for (int i = 0; i < levelNo.Length; i++)
            {
                levelNo[i] = (_levelNo * 3) + i;
            }
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i].SetActive(isLevelDone[i]);
            }
            if (rewardType == RewardType.Key && _isInteractable && levelNoDone < isLevelDone.Length)
                keyImg.SetActive(true);
            else
                keyImg.SetActive(false);
        }
    }
}
