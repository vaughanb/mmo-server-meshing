using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Insthync.GraphicSettings
{
    /// <summary>
    /// One choice of the shadows setting (off, hard only, or hard and soft), for a toggle or button. Under URP it switches
    /// the render pipeline asset's light shadows and soft shadows. (It used to set QualitySettings.shadows, which only the
    /// Built-in render pipeline reads, so under URP it did nothing; Unity 7 deprecates that setting.)
    /// </summary>
    public class ShadowsSetting : MonoBehaviour, IGraphicSetting
    {
        /// <summary>The same values as UnityEngine.ShadowQuality, so saved choices and serialized components carry over.</summary>
        public enum Setting : int
        {
            Disable = 0,
            HardOnly = 1,
            All = 2,
        }

        public const string SAVE_KEY = "GRAPHIC_SETTING_SHADOWS";
        public Setting setting = Setting.Disable;
        public Toggle toggle;
        public Button button;
        public bool applyImmediately = true;
        public bool ApplyImmediately { get { return applyImmediately; } set { applyImmediately = value; } }
        private bool _isOn;

        private void Start()
        {
            if (toggle != null)
            {
                toggle.SetIsOnWithoutNotify(GetValue() == setting);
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
                SetValue(setting);
                PlayerPrefs.SetInt(SAVE_KEY, (int)setting);
                PlayerPrefs.Save();
                QualityLevelSetting.MarkAsCustomLevel();
            }
        }

        public static void Load()
        {
            if (QualityLevelSetting.IsCustomQualityLevel())
                SetValue((Setting)PlayerPrefs.GetInt(SAVE_KEY, (int)GetValue()));
        }

        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        // The asset's toggles for these have no public setters; UrpSoftShadowSetting reaches m_SoftShadowsSupported the same way.
        private static bool GetFlag(UniversalRenderPipelineAsset asset, string field)
        {
            FieldInfo info = asset.GetType().GetField(field, Fields);
            return info != null && (bool)info.GetValue(asset);
        }

        private static void SetFlag(UniversalRenderPipelineAsset asset, string field, bool value)
        {
            FieldInfo info = asset.GetType().GetField(field, Fields);
            if (info != null)
                info.SetValue(asset, value);
        }

        /// <summary>The shadows the current quality level's URP asset casts; All when there is no URP asset.</summary>
        public static Setting GetValue()
        {
            UniversalRenderPipelineAsset asset = BaseUrpSetting.GetUniversalRenderPipelineAsset();
            if (asset == null)
                return Setting.All;
            if (!GetFlag(asset, "m_MainLightShadowsSupported"))
                return Setting.Disable;
            return GetFlag(asset, "m_SoftShadowsSupported") ? Setting.All : Setting.HardOnly;
        }

        /// <summary>Off turns the main and additional lights' shadows off; hard only and all turn them on, with soft shadows off or on.</summary>
        public static void SetValue(Setting value)
        {
            UniversalRenderPipelineAsset asset = BaseUrpSetting.GetUniversalRenderPipelineAsset();
            if (asset == null)
                return;
            bool on = value != Setting.Disable;
            SetFlag(asset, "m_MainLightShadowsSupported", on);
            SetFlag(asset, "m_AdditionalLightShadowsSupported", on);
            if (on)
                SetFlag(asset, "m_SoftShadowsSupported", value == Setting.All);
        }
    }
}
