// Unity 6.7 warns about every type with static fields that has neither [AutoStaticsCleanup] nor
// [NoAutoStaticsCleanup] (UAL0010, UAL0013). With domain reload off, [AutoStaticsCleanup] resets a type's statics
// when Play starts and stops, the way a domain reload would. ZString's statics are string-building buffers, cached
// formatters and constants set by static constructors, none of which belong to one Play. So nothing in it is reset,
// which is what [NoAutoStaticsCleanup] on every type would say. This says it for the whole library, so its own
// sources stay as they come from upstream.
using System.Diagnostics.CodeAnalysis;

[assembly: SuppressMessage("Unity.Scripting.LifecycleManagement", "UAL0010", Scope = "namespaceanddescendants", Target = "~N:Cysharp.Text", Justification = "None of ZString's statics belong to one Play.")]
[assembly: SuppressMessage("Unity.Scripting.LifecycleManagement", "UAL0013", Scope = "namespaceanddescendants", Target = "~N:Cysharp.Text", Justification = "None of ZString's statics belong to one Play.")]
