// Unity 6.7 warns about every type with static fields that has neither [AutoStaticsCleanup] nor
// [NoAutoStaticsCleanup] (UAL0010, UAL0013). With domain reload off, [AutoStaticsCleanup] resets a type's statics
// when Play starts and stops, the way a domain reload would. UniTask resets what it needs itself:
// PlayerLoopHelper.Init sets up its player loop again when Play starts with domain reload off. Its other statics are
// pools and caches that are safe to keep. So nothing in it is reset, which is what [NoAutoStaticsCleanup] on every
// type would say. This says it for the whole library, so its own sources stay as they come from upstream.
using System.Diagnostics.CodeAnalysis;

[assembly: SuppressMessage("Unity.Scripting.LifecycleManagement", "UAL0010", Scope = "namespaceanddescendants", Target = "~N:Cysharp.Threading.Tasks.Editor", Justification = "UniTask manages its own statics.")]
[assembly: SuppressMessage("Unity.Scripting.LifecycleManagement", "UAL0013", Scope = "namespaceanddescendants", Target = "~N:Cysharp.Threading.Tasks.Editor", Justification = "UniTask manages its own statics.")]
