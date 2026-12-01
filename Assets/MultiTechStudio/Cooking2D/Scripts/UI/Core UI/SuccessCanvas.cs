using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace MultiTechStudio.Cooking2D
{
    public class SuccessCanvas : MonoBehaviour
    {
        public Canvas thisCanvas;
        public ParticleSystem celebrationParticle;
        public Text countAdding;
        public Button originalBtn;
        public int finalCoins;

        private void OnEnable()
        {
            // Confetti first: before, an error further down stopped it from ever playing.
            PlayCelebration();

            if (countAdding)
            {
                countAdding.text = finalCoins.ToString();
                // The level reward (coins / key) may be given now: the win screen really showed.
                TargetManager.ConfirmLevelWon();
                try
                {
                    // Saves the level and tells the event (its "+points" line on this screen).
                    UiManager.Instance.IncrementLevel(LevelManager.LevelDisplay);
                }
                catch (System.Exception e)
                {
                    Debug.LogException(e);
                }
            }

            AudioManager.Instance.PlayTrivialSounds(AudioManager.Instance.lvlComplete);
        }

        /// <summary>
        /// The confetti sat at the same depth as the UI camera (z = 0), closer than its near clip
        /// plane, so the camera never drew it. Put it just in front of this screen, then play it.
        /// </summary>
        private void PlayCelebration()
        {
            if (celebrationParticle == null)
                return;

            Camera cam = thisCanvas != null ? thisCanvas.worldCamera : null;
            if (cam != null)
            {
                Transform fx = celebrationParticle.transform;
                Vector3 local = cam.transform.InverseTransformPoint(fx.position);
                local.z = Mathf.Max(cam.nearClipPlane + 0.5f, thisCanvas.planeDistance - 1f);
                fx.position = cam.transform.TransformPoint(local);
            }

            celebrationParticle.gameObject.SetActive(true);
            celebrationParticle.Clear(true);
            celebrationParticle.Play(true);
        }

        /* public void MoveToNextLevel()
         {
             originalBtn.enabled = false;
             GoogleMobileAd.Instatiate.ShowInterstitial();
             UiManager.Instance.Wait(0.02f, () => { UiManager.Instance.HomeScreenLoad(); });
         }*/
        public void MoveToNextLevel()
        {
            AudioManager.Instance.MakeVibrate(VibrationType.Low);

            originalBtn.enabled = false;
            GoogleMobileAd.Instatiate.ShowInterstitial();

            UiManager.Instance.Wait(0.3f, () =>
            {
                UiManager.Instance.HomeScreenLoad();
            });
        }

        public void RewardAdandMoveNext()
        {
            AudioManager.Instance.MakeVibrate(VibrationType.Low);

            originalBtn.enabled = false;
            UiManager.Instance.Wait(0.03f, () => { UiManager.Instance.HomeScreenLoad(); });
        }
        private void SetValuesOriginal(RectTransform thisRectTransform)
        {
            Vector3 position =
                Extensions.SetHandlePositionScreenSpace(thisRectTransform,
                    thisCanvas.planeDistance, thisCanvas.worldCamera);
            position.z -= 1f;
            Extensions.ScoreAdder(finalCoins);
            Extensions.PlayRealAnim(UiManager.Instance.allCanvas.playArea.coinAnims, position);

            UiManager.Instance.allCanvas.persistent.coinTxt.DOText(UiManager.TotalCoins.ToString(),
                UiManager.Instance.allCanvas.playArea.coinAnims[0].clip
                    .length, true,
                ScrambleMode.Numerals).OnComplete(() => { });
            // originalBtn.enabled = false;
        }
    }
}