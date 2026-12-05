using UnityEngine;
using UnityEngine.Rendering.Universal;
#if UNITY_7000_0_OR_NEWER
using UnityEngine.Rendering;
#endif

namespace Insthync.GraphicSettings
{
    public abstract class BaseUrpSetting : MonoBehaviour, IGraphicSetting
    {
        public static UniversalRenderPipelineAsset GetUniversalRenderPipelineAsset()
        {
            return (UniversalRenderPipelineAsset)QualitySettings.GetRenderPipelineAssetAt(QualitySettings.GetQualityLevel());
        }

#if UNITY_7000_0_OR_NEWER
        private static Volume s_shadowsVolume;
        private static ShadowsVolumeOverride s_shadows;

        /// <summary>
        /// Unity 7's URP takes the shadow distance and cascades from a ShadowsVolumeOverride in the Volume stack, and the
        /// asset's shadowDistance and shadowCascadeCount do nothing there. These settings write theirs to a global Volume
        /// of their own, above every Volume a scene has, as the HDRP version of them does.
        /// </summary>
        protected static ShadowsVolumeOverride ShadowsOverride()
        {
            if (s_shadowsVolume != null && s_shadows != null)
                return s_shadows;
            var go = new GameObject("Graphic Settings (URP)") { hideFlags = HideFlags.HideAndDontSave };
            s_shadowsVolume = go.AddComponent<Volume>();
            s_shadowsVolume.isGlobal = true;
            // Above every Volume a scene has: the player's choice outranks the scene's.
            s_shadowsVolume.priority = 10000f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.HideAndDontSave;
            s_shadows = profile.Add<ShadowsVolumeOverride>(false);
            s_shadowsVolume.sharedProfile = profile;
            return s_shadows;
        }

        /// <summary>The shadows override in effect: this setting's own if it has set one, otherwise the Volume stack's.</summary>
        protected static ShadowsVolumeOverride CurrentShadows(out bool own)
        {
            own = s_shadowsVolume != null && s_shadows != null;
            if (own)
                return s_shadows;
            VolumeStack stack = VolumeManager.instance != null ? VolumeManager.instance.stack : null;
            return stack != null ? stack.GetComponent<ShadowsVolumeOverride>() : null;
        }
#endif

        public bool applyImmediately = true;
        public bool ApplyImmediately { get { return applyImmediately; } set { applyImmediately = value; } }

        public abstract void Apply();
    }
}
