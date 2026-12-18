using System.Linq;
using Content.Shared.CCVar;
using Content.Shared.Clothing;
using Content.Shared.Dataset;
using Content.Shared.Preferences.Loadouts;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Client.Lobby.UI;

public sealed partial class HumanoidProfileEditor
{
    private readonly List<GearOption> _uniformOptions = new();
    private readonly List<GearOption> _bagOptions = new();
    private bool _refreshingRoleNames;

    private readonly record struct GearOption(ProtoId<LoadoutGroupPrototype> Group, ProtoId<LoadoutPrototype> Item);

    private void InitializeArchivedControls()
    {
        BindRoleName(ClownNameEdit, ClownRandomize, "JobClown", "MaidArchivedClown");
        BindRoleName(MimeNameEdit, MimeRandomize, "JobMime", "MaidArchivedMime");
        BindRoleName(BorgNameEdit, BorgRandomize, "JobBorg", "MaidArchivedBorg");
        UniformChoice.OnItemSelected += args => SelectGear(_uniformOptions, args.Id);
        BagChoice.OnItemSelected += args => SelectGear(_bagOptions, args.Id);
    }

    private void BindRoleName(LineEdit edit, Button randomize, string role, ProtoId<DatasetPrototype> names)
    {
        var limit = Math.Min(_maxNameLength, _cfgManager.GetCVar(CCVars.MaxLoadoutNameLength));
        edit.IsValid = text => text.Length <= limit;
        edit.OnTextChanged += args =>
        {
            if (!_refreshingRoleNames)
                ChangeRoleName(role, args.Text);
        };
        randomize.OnPressed += _ =>
        {
            var options = _prototypeManager.Index(names).Values
                .Where(name => name.Length <= limit && name != edit.Text).ToList();
            if (options.Count == 0)
                return;

            var name = IoCManager.Resolve<IRobustRandom>().Pick(options);
            ChangeRoleName(role, name);
            RefreshRoleNames();
        };
    }

    private void ChangeRoleName(string role, string text)
    {
        if (Profile == null || !_prototypeManager.TryIndex<RoleLoadoutPrototype>(role, out var proto) ||
            !proto.CanCustomizeName)
            return;

        _loadoutWindow?.Close();
        var loadout = Profile.GetLoadoutOrDefault(role, _playerManager.LocalSession, Profile.Species,
            _entManager, _prototypeManager).Clone();
        loadout.EntityName = string.IsNullOrWhiteSpace(text) ? null : text;
        Profile = Profile.WithLoadout(loadout);
        SetDirty();
    }

    private void RefreshRoleNames()
    {
        _refreshingRoleNames = true;
        try
        {
            ClownNameEdit.Text = Profile?.Loadouts.GetValueOrDefault("JobClown")?.EntityName ?? string.Empty;
            MimeNameEdit.Text = Profile?.Loadouts.GetValueOrDefault("JobMime")?.EntityName ?? string.Empty;
            BorgNameEdit.Text = Profile?.Loadouts.GetValueOrDefault("JobBorg")?.EntityName ?? string.Empty;
        }
        finally
        {
            _refreshingRoleNames = false;
        }
    }

    // Quick selectors edit the same loadout as the Jobs tab. Other jobs keep their own gear.
    private void RefreshGear()
    {
        if (Profile == null)
            return;

        var job = JobOverride ?? _controller.GetPreferredJob(Profile);
        var role = LoadoutSystem.GetJobPrototype(job.ID);
        var hint = Loc.GetString("maid-profile-gear-hint", ("job", job.LocalizedName));
        UniformChoice.ToolTip = BagChoice.ToolTip = hint;
        UniformChoice.Clear();
        BagChoice.Clear();
        _uniformOptions.Clear();
        _bagOptions.Clear();
        if (_prototypeManager.TryIndex<RoleLoadoutPrototype>(role, out var proto))
        {
            var loadout = Profile.GetLoadoutOrDefault(role, _playerManager.LocalSession, Profile.Species,
                _entManager, _prototypeManager);
            foreach (var groupId in proto.Groups)
            {
                if (!_prototypeManager.TryIndex(groupId, out var group) || group.Hidden ||
                    group.MaxLimit != 1 || !group.IsSpeciesAllowed(Profile.Species))
                    continue;

                foreach (var itemId in group.Loadouts)
                {
                    if (!_prototypeManager.TryIndex(itemId, out var item))
                        continue;

                    var uniform = item.Equipment.ContainsKey("jumpsuit");
                    if (!uniform && !item.Equipment.ContainsKey("back"))
                        continue;

                    if (!loadout.IsValid(Profile, _playerManager.LocalSession, itemId, IoCManager.Instance!, out _))
                        continue;

                    var options = uniform ? _uniformOptions : _bagOptions;
                    var button = uniform ? UniformChoice : BagChoice;
                    var label = item.ID switch
                    {
                        "GreyJumpsuit" => Loc.GetString("maid-profile-jumpsuit"),
                        "GreyJumpskirt" => Loc.GetString("maid-profile-jumpskirt"),
                        "CommonBackpack" => Loc.GetString("maid-profile-backpack"),
                        "CommonSatchel" => Loc.GetString("maid-profile-satchel"),
                        "CommonDuffel" => Loc.GetString("maid-profile-duffel"),
                        _ => _entManager.System<LoadoutSystem>().GetName(item),
                    };
                    button.AddItem(label, options.Count);
                    if (loadout.SelectedLoadouts.TryGetValue(groupId, out var selected) &&
                        selected.Any(entry => entry.Prototype == itemId))
                        button.SelectId(options.Count);
                    options.Add(new GearOption(groupId, itemId));
                }
            }
        }

        SetGearAvailability(UniformChoice, _uniformOptions.Count);
        SetGearAvailability(BagChoice, _bagOptions.Count);
    }

    private static void SetGearAvailability(OptionButton button, int count)
    {
        button.Disabled = count == 0;
        if (count == 0)
            button.AddItem(Loc.GetString("maid-profile-none"));
    }

    private void SelectGear(List<GearOption> options, int index)
    {
        if (Profile == null || (uint) index >= options.Count)
            return;

        var role = LoadoutSystem.GetJobPrototype((JobOverride ?? _controller.GetPreferredJob(Profile)).ID);
        var (group, item) = options[index];
        var loadout = Profile.GetLoadoutOrDefault(role, _playerManager.LocalSession, Profile.Species,
            _entManager, _prototypeManager).Clone();
        if (!loadout.SelectedLoadouts.TryGetValue(group, out var selected) ||
            selected.Any(entry => entry.Prototype == item) ||
            !loadout.AddLoadout(group, item, _prototypeManager))
            return;

        _loadoutWindow?.Close();
        Profile = Profile.WithLoadout(loadout);
        ReloadPreview();
    }
}
