// Unity 6.5 made these attributes public, and Unity 6.7 warns about every type with static fields that has
// neither (UAL0010, UAL0013). With domain reload off, [AutoStaticsCleanup] resets a type's statics when Play starts
// and stops, the way a domain reload would; [NoAutoStaticsCleanup] keeps them. Older editors get these
// stand-ins, which do nothing.
// The .NET hosts in Hosts~ compile this folder together with SharedData, which has its own, so these are
// for Unity only.
#if UNITY_5_3_OR_NEWER && !UNITY_6000_5_OR_NEWER
using System;

namespace Unity.Scripting.LifecycleManagement
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Event, AllowMultiple = true)]
    internal sealed class AutoStaticsCleanupAttribute : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Event)]
    internal sealed class NoAutoStaticsCleanupAttribute : Attribute
    {
    }
}
#endif
