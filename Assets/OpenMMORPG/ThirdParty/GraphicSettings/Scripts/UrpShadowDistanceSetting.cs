using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_7000_0_OR_NEWER
using UnityEngine.Rendering.Universal;
#endif

namespace Insthync.GraphicSettings
{
    public class UrpShadowDistanceSetting : BaseUrpSetting
    {
        public const string SAVE_KEY = "URP_GRAPHIC_SETTING_SHADOW_DISTANCE";
        public Slider slider;
        public float valueChangeStepOnClick = 1f;
        public Button buttonIncrease;
        public Button buttonDecrease;
        public Text textValue;
        public TMP_Text tmpTextValue;
        public string valueFormat = "{0}";

        private void Start()
        {
            slider.SetValueWithoutNotify(GetValue());
            slider.onValueChanged.AddListener(OnValueChanged);
            if (buttonIncrease != null)
                buttonIncrease.onClick.AddListener(OnClickIncrease);
            if (buttonDecrease != null)
                buttonDecrease.onClick.AddListener(OnClickDecrease);
            if (textValue != null)
                textValue.text = string.Format(valueFormat, slider.value.ToString("N0"));
            if (tmpTextValue != null)
                tmpTextValue.text = string.Format(valueFormat, slider.value.ToString("N0"));
        }

        private void OnDestroy()
        {
            slider.onValueChanged.RemoveListener(OnValueChanged);
            if (buttonIncrease != null)
                buttonIncrease.onClick.RemoveListener(OnClickIncrease);
            if (buttonDecrease != null)
                buttonDecrease.onClick.RemoveListener(OnClickDecrease);
        }

        public void OnClickIncrease()
        {
            slider.value += valueChangeStepOnClick;
        }

        public void OnClickDecrease()
        {
            slider.value -= valueChangeStepOnClick;
        }

        public void OnValueChanged(float value)
        {
            if (ApplyImmediately)
                Apply();
            if (textValue != null)
                textValue.text = string.Format(valueFormat, value.ToString("N0"));
            if (tmpTextValue != null)
                tmpTextValue.text = string.Format(valueFormat, value.ToString("N0"));
        }

        public override void Apply()
        {
            SetValue(slider.value);
            PlayerPrefs.SetFloat(SAVE_KEY, slider.value);
            PlayerPrefs.Save();
            QualityLevelSetting.MarkAsCustomLevel();
        }

        public static void Load()
        {
            if (QualityLevelSetting.IsCustomQualityLevel())
                SetValue(PlayerPrefs.GetFloat(SAVE_KEY, GetValue()));
        }

        public static float GetValue()
        {
#if UNITY_7000_0_OR_NEWER
            // Unity 7 reads the shadow distance from a ShadowsVolumeOverride, not the asset (see BaseUrpSetting.ShadowsOverride).
            ShadowsVolumeOverride shadows = CurrentShadows(out bool own);
            if (shadows != null && (!own || shadows.maxShadowDistance.overrideState))
                return shadows.maxShadowDistance.value;
            return 50f;
#else
            var asset = GetUniversalRenderPipelineAsset();
            return asset.shadowDistance;
#endif
        }

        public static void SetValue(float value)
        {
#if UNITY_7000_0_OR_NEWER
            ShadowsOverride().maxShadowDistance.Override(Mathf.Max(0f, value));
#else
            var asset = GetUniversalRenderPipelineAsset();
            asset.shadowDistance = (float)value;
#endif
        }
    }
}
