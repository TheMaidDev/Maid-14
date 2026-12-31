// SPDX-FileCopyrightText: 2024 Ed <96445749+TheShuEd@users.noreply.github.com>
// SPDX-FileCopyrightText: 2025 Aiden <28298836+Aidenkrz@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Client.DamageState; // MAID
using Content.Shared.Mobs.Systems; // MAID
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Robust.Client.GameObjects;

namespace Content.Client.Movement.Systems;

/// <summary>
/// Controls the switching of motion and standing still animation
/// </summary>
public sealed class ClientSpriteMovementSystem : SharedSpriteMovementSystem
{
    [Dependency] private readonly SpriteSystem _sprite = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!; // MAID

    private EntityQuery<SpriteComponent> _spriteQuery;

    public override void Initialize()
    {
        base.Initialize();

        _spriteQuery = GetEntityQuery<SpriteComponent>();

        SubscribeLocalEvent<SpriteMovementComponent, AfterAutoHandleStateEvent>(OnAfterAutoHandleState);
    }

    private void OnAfterAutoHandleState(Entity<SpriteMovementComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (!_spriteQuery.TryGetComponent(ent, out var sprite))
            return;

        if (ent.Comp.IsMoving)
        {
            foreach (var (layer, state) in ent.Comp.MovementLayers)
            {
                if (IsDrawnAsDamaged(ent, sprite, layer)) // MAID
                    continue;

                _sprite.LayerSetData((ent.Owner, sprite), layer, state);
            }
        }
        else
        {
            foreach (var (layer, state) in ent.Comp.NoMovementLayers)
            {
                if (IsDrawnAsDamaged(ent, sprite, layer)) // MAID
                    continue;

                _sprite.LayerSetData((ent.Owner, sprite), layer, state);
            }
        }
    }

    // MAID BEGIN
    /// <summary>
    /// Whether this layer shows that the mob is in crit or dead, moving must not make it look alive again.
    /// </summary>
    private bool IsDrawnAsDamaged(Entity<SpriteMovementComponent> ent, SpriteComponent sprite, string layer)
    {
        if (!HasComp<DamageStateVisualsComponent>(ent) || !_mobState.IsIncapacitated(ent))
            return false;

        if (!_sprite.LayerMapTryGet((ent.Owner, sprite), layer, out var index, false))
            return false;

        return _sprite.LayerMapTryGet((ent.Owner, sprite), DamageStateVisualLayers.Base, out var baseIndex, false) && index == baseIndex
            || _sprite.LayerMapTryGet((ent.Owner, sprite), DamageStateVisualLayers.BaseUnshaded, out var unshadedIndex, false) && index == unshadedIndex;
    }
    // MAID END
}