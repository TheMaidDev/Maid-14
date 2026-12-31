// SPDX-FileCopyrightText: 2026 Muzy <190430566+Muzy886@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using Content.Server._Goobstation.Wizard.Systems;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Managers;
using Content.Server.GameTicking;
using Content.Server.Ghost.Components;
using Content.Server.Mind;
using Content.Server.Preferences.Managers;
using Content.Server.Roles.Jobs;
using Content.Shared.Actions;
using Content.Shared.CCVar;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.Eye;
using Content.Goobstation.Maths.FixedPoint;
using Content.Shared.Follower;
using Content.Shared.Ghost;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Systems;
using Content.Shared.NameModifier.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Storage.Components;
using Content.Shared.Tag;
using Content.Shared._White.Xenomorphs.Infection;
using Content.Shared._White.Antag;
using Content.Shared.Humanoid;
using Content.Shared.Roles;
using Content.Shared.SSDIndicator;
using Robust.Server.GameObjects;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared._Shitmed.Body;
using Content.Shared._Shitmed.Damage;
using Content.Shared._Shitmed.Targeting;
using Content.Shared._EinsteinEngines.Silicon.Components;
using Content.Shared.Warps;
using Content.Shared._Maid.Administration;
using Content.Goobstation.Shared.Bingle;
using Content.Goobstation.Shared.Blob.Components;
using Content.Goobstation.Shared.SlaughterDemon;
using Content.Server.Ghost.Roles;
using Content.Server.Guardian;
using Content.Server.Objectives.Components;
using Content.Server.Polymorph.Components;
using Content.Server.Roles;
using Content.Server._Maid.GhostTeleportMenu;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.NukeOps;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Zombies;
using Robust.Shared.Utility;

namespace Content.Server.Ghost
{
    /// <summary>
    /// The ghost teleport menu of Maid: who is shown, in which group and under which job.
    /// </summary>
    public sealed partial class GhostSystem
    {
        [Dependency] private readonly SharedRoleSystem _roles = default!; //Maid edit
        [Dependency] private readonly NpcFactionSystem _faction = default!; //Maid edit

        private static readonly ProtoId<DepartmentPrototype> SiliconDepartment = "Silicon";
        private static readonly ProtoId<DepartmentPrototype> SpecificDepartment = "Specific";
        private static readonly ProtoId<DepartmentPrototype> CentralCommandDepartment = "CentralCommand";
        private static readonly ProtoId<DepartmentPrototype> CommandDepartment = "Command";
        private static readonly ProtoId<AntagonistPrototype> UnknownAntagonist = "globalAntagonistUnknown";
        private static readonly ProtoId<JobPrototype> BorgJob = "Borg";
        private static readonly ProtoId<RoleTypePrototype> AnimalRoleType = "SentientAnimal";
        private static readonly ProtoId<RoleTypePrototype> SiliconRoleType = "Silicon";
        private static readonly ProtoId<NpcFactionPrototype> SyndicateFaction = "Syndicate";
        private static readonly ProtoId<NpcFactionPrototype> CrewFaction = "NanoTrasen";
        private static readonly HashSet<ProtoId<DamageContainerPrototype>> AnimalDamageContainers =
            ["Biological", "BiologicalMetaphysical"];
        private static readonly HashSet<ProtoId<SpeciesPrototype>> AnimalSpecies = ["Monkey", "Kobold"];
        private static readonly HashSet<ProtoId<AntagPrototype>> UnnamedAntagonists =
            ["GenericAntagonist", "GenericTeamAntagonist"];
        private static readonly ProtoId<AntagonistPrototype> ZombieAntagonist = "globalAntagonistZombie";
        private static readonly ProtoId<AntagonistPrototype> NukeopsAntagonist = "globalAntagonistNukeops";
        private static readonly EntProtoId Hellspawn = "MobHellspawn";
        private const int CreatureAntagonistWeight = 50;

        private List<GhostWarpPlace> GetLocationWarps()
        {
            var warps = new List<GhostWarpPlace>();
            var allQuery = AllEntityQuery<WarpPointComponent>();

            while (allQuery.MoveNext(out var uid, out var warp))
            {
                warps.Add(new GhostWarpPlace(GetNetEntity(uid), warp.Location ?? Name(uid), Description(uid)));
            }

            return warps;
        }

        /// <summary>
        /// Everyone the ghost teleport menu lists, except <paramref name="except"/>.
        /// </summary>
        public void GetPlayerAndAntagonistWarps(
            EntityUid except,
            out List<GhostWarpPlayer> players,
            out List<GhostWarpGlobalAntagonist> antagonists)
        {
            players = new List<GhostWarpPlayer>();
            antagonists = new List<GhostWarpGlobalAntagonist>();

            // Paused bodies are in cryosleep or stored by a polymorph.
            var query = EntityQueryEnumerator<MindContainerComponent, MetaDataComponent>();
            while (query.MoveNext(out var uid, out var mindContainer, out var meta))
            {
                if (uid == except)
                    continue;

                if (TryComp<AdminInvisibilityComponent>(uid, out var adminInvisibility) && adminInvisibility.Invisible) // MAID admin invisibility
                    continue;

                // A guardian gives away its host.
                if (HasComp<GuardianComponent>(uid))
                    continue;

                var isDead = _mobState.IsDead(uid);
                var isGhost = _ghostQuery.HasComp(uid);
                var isHumanoid = TryComp<HumanoidAppearanceComponent>(uid, out var humanoid);
                var mind = mindContainer.Mind ?? mindContainer.LastMind;
                if (Deleted(mind))
                    mind = null;

                // Only an abandoned body of the crew keeps the job of its last player.
                var isCrew = isHumanoid || IsCrewSilicon(uid, mind);
                if (!isCrew && mindContainer.Mind == null)
                    mind = null;

                var isAnimalSpecies = humanoid != null && AnimalSpecies.Contains(humanoid.Species);

                // Bots and nameless corpses. Zombies can be taken over by a ghost, like the creatures listed below.
                if (!isGhost
                    && !HadPlayer(mindContainer)
                    && (isDead || !HasComp<ZombieComponent>(uid) || !IsOnStationMap(uid)))
                {
                    continue;
                }

                if (!isDead && !isGhost)
                {
                    // Listed below.
                    if (HasComp<GlobalAntagonistComponent>(uid))
                        continue;

                    if (TryGetOpenAntagonist(uid, mind, isHumanoid && !isAnimalSpecies, out var openAntagonist))
                    {
                        antagonists.Add(GetAntagonistWarp(uid, openAntagonist));
                        continue;
                    }

                    if (mind != null && !isHumanoid && IsHostileCreature(uid, mind.Value))
                    {
                        antagonists.Add(GetCreatureWarp(uid, mind.Value));
                        continue;
                    }
                }

                if (isAnimalSpecies && mind == null)
                    continue;

                if (!isCrew && !isGhost && (isDead || mind == null || !HasComp<MobStateComponent>(uid)))
                    continue;

                var departmentId = SpecificDepartment.Id;
                string jobName;

                if (!isHumanoid && !isGhost && IsSilicon(uid))
                {
                    var isStationSilicon = IsStationSilicon(uid);
                    departmentId = isStationSilicon ? SiliconDepartment.Id : SpecificDepartment.Id;
                    jobName = isStationSilicon ? GetSiliconName(uid) : Loc.GetString("ghost-teleport-menu-unknown-job");
                }
                else if (_jobs.MindTryGetJob(GetJobMind(uid, mind), out var jobPrototype))
                {
                    jobName = Loc.GetString(jobPrototype.Name);
                    departmentId = GetDepartmentId(jobPrototype.ID);
                }
                else if (!isGhost && IsAnimal(uid, mind, isHumanoid, isAnimalSpecies))
                {
                    jobName = Loc.GetString(_prototypeManager.Index(AnimalRoleType).Name);
                }
                else
                {
                    jobName = Loc.GetString("ghost-teleport-menu-unknown-job");
                }

                // Silicons have no SSD indicator.
                var isSsd = TryComp<SSDIndicatorComponent>(uid, out var indicator)
                    ? indicator.IsSSD
                    : IsSilicon(uid) && !HasComp<ActorComponent>(uid);
                var isLeft = mind != null && !isDead && isSsd;

                players.Add(new GhostWarpPlayer(
                    GetNetEntity(uid),
                    meta.EntityName,
                    jobName,
                    departmentId,
                    isGhost,
                    isLeft,
                    isDead,
                    !isDead && !isGhost)); // Critical players and the station AI are alive too.
            }

            var antagMobs = EntityQueryEnumerator<GlobalAntagonistComponent, MetaDataComponent>();
            while (antagMobs.MoveNext(out var uid, out var antagonist, out var meta))
            {
                if (uid == except || _mobState.IsDead(uid))
                    continue;

                // Without a player they are a threat only near the station, not on expeditions or Lavaland.
                if (!HadPlayer(CompOrNull<MindContainerComponent>(uid)) && !IsOnStationMap(uid))
                    continue;

                if (TryComp<AdminInvisibilityComponent>(uid, out var adminInvisibility) && adminInvisibility.Invisible) // MAID admin invisibility
                    continue;

                if (!_prototypeManager.TryIndex(antagonist.AntagonistPrototype ?? UnknownAntagonist, out var proto)
                    && !_prototypeManager.TryIndex(UnknownAntagonist, out proto))
                {
                    continue;
                }

                antagonists.Add(GetAntagonistWarp(uid, proto));
            }
        }

        private static bool HadPlayer(MindContainerComponent? mindContainer)
        {
            return mindContainer?.Mind != null || mindContainer?.LastMind != null;
        }

        private bool IsOnStationMap(EntityUid uid)
        {
            return Transform(uid).MapID == _gameTicker.DefaultMap;
        }

        private GhostWarpGlobalAntagonist GetAntagonistWarp(EntityUid uid, AntagonistPrototype antagonist)
        {
            return new GhostWarpGlobalAntagonist(
                GetNetEntity(uid),
                Name(uid),
                Loc.GetString(antagonist.Name),
                Loc.GetString(antagonist.Description),
                antagonist.Weight);
        }

        /// <summary>
        /// A paradox clone has no job of its own, which would tell it apart from the original.
        /// </summary>
        private EntityUid? GetJobMind(EntityUid uid, EntityUid? mind)
        {
            if (mind != null
                && _roles.MindHasRole<ParadoxCloneRoleComponent>(mind.Value)
                && TryComp<TargetOverrideComponent>(uid, out var original)
                && !Deleted(original.Target))
            {
                return original.Target;
            }

            return mind;
        }

        private string GetDepartmentId(string job)
        {
            if (!_jobs.TryGetDepartment(job, out var department))
                return SpecificDepartment.Id;

            // Every head is with the command, not with the department they lead.
            return department.ID != CentralCommandDepartment.Id
                   && _prototypeManager.Index(CommandDepartment).Roles.Contains(job)
                ? CommandDepartment.Id
                : department.ID;
        }

        private bool IsAnimal(EntityUid uid, EntityUid? mind, bool isHumanoid, bool isAnimalSpecies)
        {
            if (isAnimalSpecies)
                return true;

            if (TryComp<MindComponent>(mind, out var mindComp) && mindComp.RoleType == AnimalRoleType)
                return true;

            // Not the role of the player: an animal called by a hidden antagonist looks the same as any other.
            return !isHumanoid
                   && CompOrNull<DamageableComponent>(uid)?.DamageContainerID is { } container
                   && AnimalDamageContainers.Contains(container);
        }

        private bool IsSilicon(EntityUid uid)
        {
            return HasComp<BorgChassisComponent>(uid) || HasComp<GhostMenuSiliconComponent>(uid);
        }

        /// <summary>
        /// Borgs of the syndicate, xenoborgs and other strangers are not listed with those of the station.
        /// </summary>
        private bool IsStationSilicon(EntityUid uid)
        {
            return IsSilicon(uid) && (!HasComp<BorgChassisComponent>(uid) || _faction.IsMember(uid, CrewFaction));
        }

        /// <summary>
        /// By the body and not by the mind, which can be of a crew member turned into a borg.
        /// </summary>
        private string GetSiliconName(EntityUid uid)
        {
            if (HasComp<BorgChassisComponent>(uid))
                return Loc.GetString(_prototypeManager.Index(BorgJob).Name);

            if (CompOrNull<GhostMenuSiliconComponent>(uid)?.Job is { } job)
                return Loc.GetString(_prototypeManager.Index(job).Name);

            return Loc.GetString(_prototypeManager.Index(SiliconRoleType).Name);
        }

        /// <summary>
        /// A borg or an AI picked as a job in the lobby, unlike the ones taken as a ghost role.
        /// </summary>
        private bool IsCrewSilicon(EntityUid uid, EntityUid? mind)
        {
            return mind != null
                   && IsStationSilicon(uid)
                   && _jobs.MindTryGetJob(mind, out var job)
                   && _prototypeManager.Index(SiliconDepartment).Roles.Contains(job.ID)
                   && !_roles.MindHasRole<GhostRoleMarkerRoleComponent>(mind.Value);
        }

        /// <summary>
        /// Only the antagonists that everyone recognizes on sight are open: the menu must not reveal the hidden ones.
        /// </summary>
        private bool TryGetOpenAntagonist(
            EntityUid uid,
            EntityUid? mind,
            bool isPerson,
            [NotNullWhen(true)] out AntagonistPrototype? antagonist)
        {
            antagonist = null;

            if (HasComp<ZombieComponent>(uid))
                return _prototypeManager.TryIndex(ZombieAntagonist, out antagonist);

            if (mind == null)
                return false;

            // Reinforcements called by the operatives have no nuclear operative role.
            if (isPerson && HasComp<NukeOperativeComponent>(uid))
                return _prototypeManager.TryIndex(NukeopsAntagonist, out antagonist);

            foreach (var role in _roles.MindGetAllRoleInfo(mind.Value))
            {
                if (role.Antagonist
                    && _prototypeManager.TryIndex<AntagPrototype>(role.Prototype, out var antag)
                    && _prototypeManager.TryIndex(antag.GlobalAntagonist, out antagonist))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether a creature controlled by a player belongs with the antagonists: by its role or by its nature.
        /// </summary>
        private bool IsHostileCreature(EntityUid uid, EntityUid mind)
        {
            // Animals called by a syndicate agent are as hidden as the agent.
            if (IsSilicon(uid) || _faction.IsMember(uid, SyndicateFaction))
                return false;

            // These are not meant to be in the game, so they have no group on purpose.
            if (HasComp<BingleComponent>(uid)
                || HasComp<SlaughterDemonComponent>(uid)
                || HasComp<BlobMobComponent>(uid)
                || HasComp<BlobObserverComponent>(uid)
                || Prototype(uid)?.ID == Hellspawn.Id)
            {
                return false;
            }

            var antagRoles = _roles.MindGetAllRoleInfo(mind).Where(role => role.Antagonist).ToList();

            // A role with its own name that is not open belongs to a hidden antagonist.
            if (antagRoles.Any(role => !UnnamedAntagonists.Contains(role.Prototype)))
                return false;

            if (antagRoles.Count > 0)
                return true;

            // Someone turned into a creature for a while is still listed with their job.
            if (HasComp<PolymorphedEntityComponent>(uid))
                return false;

            return HasComp<GhostMenuGroupComponent>(uid)
                   || TryComp<NpcFactionMemberComponent>(uid, out var factions)
                   && factions.Factions.Count > 0
                   && _faction.IsFactionHostile(CrewFaction, (uid, factions));
        }

        private GhostWarpGlobalAntagonist GetCreatureWarp(EntityUid uid, EntityUid mind)
        {
            if (_prototypeManager.TryIndex(CompOrNull<GhostMenuGroupComponent>(uid)?.Group, out var group))
                return GetAntagonistWarp(uid, group);

            return new GhostWarpGlobalAntagonist(
                GetNetEntity(uid),
                Name(uid),
                GetCreatureKind(uid, mind),
                Description(uid),
                CreatureAntagonistWeight);
        }

        private string GetCreatureKind(EntityUid uid, EntityUid mind)
        {
            // Creatures that can be antagonists by themselves have a proper name in their ghost role.
            if (_roles.MindIsAntagonist(mind)
                && _roles.MindHasRole<GhostRoleMarkerRoleComponent>(mind, out var ghostRole)
                && !string.IsNullOrWhiteSpace(ghostRole.Value.Comp2.Name))
            {
                return ghostRole.Value.Comp2.Name;
            }

            // Not the name of the entity: it can have a number or a name of its own.
            var kind = Prototype(uid)?.Name;
            if (string.IsNullOrWhiteSpace(kind))
                kind = Name(uid);

            return string.IsNullOrEmpty(kind) ? kind : char.ToUpper(kind[0]) + kind[1..];
        }
    }
}
