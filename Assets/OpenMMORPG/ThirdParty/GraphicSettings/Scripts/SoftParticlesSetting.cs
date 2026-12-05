using UnityEngine;
using UnityEngine.UI;

namespace Insthync.GraphicSettings
{
    /// <summary>
    /// The Built-in render pipeline's soft particles (QualitySettings.softParticles). URP and HDRP do not read it. Unity 7
    /// deprecates the setting, so there this keeps the value without applying it.
    /// </summary>
    public class SoftParticlesSetting : MonoBehaviour, IGraphicSetting
    {
        public const string SAVE_KEY = "GRAPHIC_SETTING_SOFT_PARTICLES";

#if UNITY_7000_0_OR_NEWER
        private static bool s_softParticles;
        private static bool SoftParticles { get { return s_softParticles; } set { s_softParticles = value; } }
#else
        private static bool SoftParticles { get { return QualitySettings.softParticles; } set { QualitySettings.softParticles = value; } }
#endif

        public bool setting;
        public Toggle toggle;
        public Button button;
        public bool applyImmediately = true;
        public bool ApplyImmediately { get { return applyImmediately; } set { applyImmediately = value; } }

        private bool _isOn;

        private void Start()
        {
            if (toggle != null)
            {
                toggle.SetIsOnWithoutNotify(SoftParticles == setting);
                toggle.onValueChanged.AddListener(OnToggle);
            }
            if (button != null)
                button.onClick.AddListener(OnClick);
        }

        private void OnDestroy()
        {
            if (toggle != null)
                toggle.onValueChanged.RemoveListener(OnToggle);
            if (button != null)
                button.onClick.RemoveListener(OnClick);
        }

        public void OnToggle(bool isOn)
        {
            this._isOn = isOn;
            if (isOn)
                OnClick();
        }

        public void OnClick()
        {
            if (ApplyImmediately)
            {
                _isOn = true;
                Apply();
            }
        }

        public void Apply()
        {
            if (_isOn)
            {
                SoftParticles = setting;
                PlayerPrefs.SetInt(SAVE_KEY, setting ? 1 : 0);
                PlayerPrefs.Save();
                QualityLevelSetting.MarkAsCustomLevel();
            }
        }

        public static void Load()
        {
            if (QualityLevelSetting.IsCustomQualityLevel())
                SoftParticles = PlayerPrefs.GetInt(SAVE_KEY, SoftParticles ? 1 : 0) > 0;
        }
    }
}
