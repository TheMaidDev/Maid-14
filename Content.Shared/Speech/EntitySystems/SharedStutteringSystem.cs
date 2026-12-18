// SPDX-FileCopyrightText: 2021 Vera Aguilera Puerto <6766154+Zumorica@users.noreply.github.com>
// SPDX-FileCopyrightText: 2021 pointer-to-null <91910481+pointer-to-null@users.noreply.github.com>
// SPDX-FileCopyrightText: 2022 Acruid <shatter66@gmail.com>
// SPDX-FileCopyrightText: 2022 wrexbe <81056464+wrexbe@users.noreply.github.com>
// SPDX-FileCopyrightText: 2023 Ilushkins33 <128389588+Ilushkins33@users.noreply.github.com>
// SPDX-FileCopyrightText: 2023 Vordenburg <114301317+Vordenburg@users.noreply.github.com>
// SPDX-FileCopyrightText: 2023 metalgearsloth <31366439+metalgearsloth@users.noreply.github.com>
// SPDX-FileCopyrightText: 2025 Aiden <28298836+Aidenkrz@users.noreply.github.com>
//
// SPDX-License-Identifier: MIT

using Content.Shared.StatusEffect;
using Robust.Shared.Prototypes;

namespace Content.Shared.Speech.EntitySystems;

public abstract class SharedStutteringSystem : EntitySystem
{
    // MAID BEGIN timed stuttering
    protected static readonly EntProtoId TimedStutter = "MaidTimedStutter";
    [Dependency] protected readonly Content.Shared.StatusEffectNew.StatusEffectsSystem TimedEffects = default!;
    // MAID END timed stuttering

    public static readonly ProtoId<StatusEffectPrototype> StutterKey = "Stutter";

    [Dependency] private readonly StatusEffectsSystem _statusEffectsSystem = default!;

    // For code in shared... I imagine we ain't getting accent prediction anytime soon so let's not bother.
    public virtual void DoStutter(EntityUid uid, TimeSpan time, bool refresh, StatusEffectsComponent? status = null)
    {
    }

    public virtual void DoRemoveStutterTime(EntityUid uid, double timeRemoved)
    {
        // MAID timed stuttering
        if (timeRemoved > 0 && TimedEffects.TryAddTime(uid, TimedStutter, -TimeSpan.FromSeconds(timeRemoved)))
            return;

        _statusEffectsSystem.TryRemoveTime(uid, StutterKey, TimeSpan.FromSeconds(timeRemoved));
    }

    public void DoRemoveStutter(EntityUid uid, double timeRemoved)
    {
        TimedEffects.TryRemoveStatusEffect(uid, TimedStutter); // MAID timed stuttering
       _statusEffectsSystem.TryRemoveStatusEffect(uid, StutterKey);
    }
}