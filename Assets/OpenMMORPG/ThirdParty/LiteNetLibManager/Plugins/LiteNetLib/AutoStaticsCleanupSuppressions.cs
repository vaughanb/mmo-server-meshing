// Unity 6.7 warns about every type with static fields that has neither [AutoStaticsCleanup] nor
// [NoAutoStaticsCleanup] (UAL0010, UAL0013). With domain reload off, [AutoStaticsCleanup] resets a type's statics
// when Play starts and stops, the way a domain reload would. LiteNetLib's statics are constant tables, a shared
// encoder, scratch lists, reflection caches and its debug logger, none of which belong to one Play. So nothing in it
// is reset, which is what [NoAutoStaticsCleanup] on every type would say. This says it for the whole library, so its
// own sources stay as they come from upstream.
using System.Diagnostics.CodeAnalysis;

[assembly: SuppressMessage("Unity.Scripting.LifecycleManagement", "UAL0010", Scope = "namespaceanddescendants", Target = "~N:LiteNetLib", Justification = "None of LiteNetLib's statics belong to one Play.")]
[assembly: SuppressMessage("Unity.Scripting.LifecycleManagement", "UAL0013", Scope = "namespaceanddescendants", Target = "~N:LiteNetLib", Justification = "None of LiteNetLib's statics belong to one Play.")]
