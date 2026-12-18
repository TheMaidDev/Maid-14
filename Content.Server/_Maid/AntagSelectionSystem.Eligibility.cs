using Content.Server.Administration.Managers;
using Content.Server.Antag.Components;
using Content.Shared.CCVar;
using Content.Shared.Preferences;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.Antag;

public sealed partial class AntagSelectionSystem
{
    [Dependency] private readonly MobStateSystem _candidateState = default!;
    [Dependency] private readonly IBanManager _roleBans = default!;
    [Dependency] private readonly IConfigurationManager _roleConfig = default!;
    [Dependency] private readonly IPrototypeManager _rolePrototypes = default!;

    internal static bool HasAntagBan(HashSet<string>? bans, AntagSelectionDefinition definition)
    {
        if (bans == null)
            return false;

        if (bans.Contains("Job:AntagRole"))
            return true;

        foreach (var role in definition.PrefRoles)
        {
            if (bans.Contains($"Antag:{role.Id}"))
                return true;
        }

        return false;
    }

    // Fallback preferences only change priority. Bans and the requirements of the
    // actual role still apply, including when the assignment is delayed.
    private bool MeetsAntagRequirements(ICommonSession session, AntagSelectionDefinition definition)
    {
        var bans = _roleBans.GetRoleBans(session.UserId);
        if (HasAntagBan(bans, definition))
            return false;

        foreach (var role in definition.PrefRoles)
        {
            if (!_roleConfig.GetCVar(CCVars.GameRoleTimers) ||
                _role.GetAntagRequirement(role) is not { Count: > 0 } requirements)
                continue;

            if (!_playTime.TryGetTrackerTimes(session, out var times))
                return false;

            var profile = _pref.GetPreferences(session.UserId).SelectedCharacter as HumanoidCharacterProfile;
            foreach (var requirement in requirements)
            {
                if (!requirement.Check(EntityManager, _rolePrototypes, profile, times, out _))
                    return false;
            }
        }

        return true;
    }
}
