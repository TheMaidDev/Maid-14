using Content.Shared.Paper;

namespace Content.Server._Maid.Economy;

public sealed class CommandBudgetSystem : EntitySystem
{
    [Dependency] private readonly BankAccountSystem _bankAccount = default!;
    [Dependency] private readonly PaperSystem _paper = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CommandBudgetPinPaperComponent, MapInitEvent>(OnMapInit, after: [typeof(PaperSystem)]);
    }

    private void OnMapInit(Entity<CommandBudgetPinPaperComponent> ent, ref MapInitEvent args)
    {
        if (_bankAccount.TryGetBudgetAccount(ent, out var account))
            _paper.SetContent(ent.Owner, Loc.GetString("command-budget-pin-message", ("pin", account.Pin)));
    }
}
