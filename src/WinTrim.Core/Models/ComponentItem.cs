namespace WinTrim.Core.Models;

public enum RiskLevel { Safe, Caution, Risky, Protected }
public enum ComponentKind { AppxPackage, DismPackage, OptionalFeature, SystemService, OfflinePolicy, ProtectedCore, ProtectedDriver }

public sealed record ComponentItem(
    string Id,
    string DisplayName,
    string Category,
    ComponentKind Kind,
    RiskLevel Risk,
    int SizeMb,
    int RamMb,
    int ProcessCount,
    string Description,
    IReadOnlyList<string> DependsOn,
    IReadOnlyList<string> RequiredBy
);

public sealed record GuardResult(
    bool IsAllowed,
    bool RequiresExplicitConfirmation,
    int SafetyScore,
    IReadOnlyList<string> BlockingReasons,
    IReadOnlyList<string> Warnings
);

public sealed record TweakItem(
    string Id,
    string Title,
    string Category,
    string FeatureNumber,
    string Description,
    string RegistryHint,
    bool DefaultEnabled
);
