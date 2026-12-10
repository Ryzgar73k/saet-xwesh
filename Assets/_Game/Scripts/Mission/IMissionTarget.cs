using System;

namespace MobileTacticalFPS.Mission
{
    public interface IMissionTarget
    {
        string TargetDisplayName { get; }
        bool IsDefeated { get; }
        bool HasEscaped { get; }

        event Action<IMissionTarget> TargetDefeated;
        event Action<IMissionTarget> TargetEscaped;
    }
}
