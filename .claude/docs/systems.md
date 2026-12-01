# Systems

Entry point for documentation of individual content systems (gameplay systems such as interaction, inventory, damage, shuttles). Each documented system gets `systems/<system>.md`; a system with sub-aspects gets a hub file plus children in `systems/<system>/`. Engine-level mechanics (how systems, events and components work) are in `ecs.md` and `ecs/`.

- [bush-disguise.md](systems/bush-disguise.md): picking up a potted plant to become it (hand-held two-handed item, hidden player plus visual entity, identity override, mob-like plant physics).
- [discord-feed.md](systems/discord-feed.md): admin chat and new-player events copied to Discord channels via webhooks, plus operator setup (CVars, where the webhook URL goes).
- [campfire.md](systems/campfire.md): bonfires as fuelled fires (feed with wood/cloth, light with a hot item) that heat items lying on them so temperature-based recipes cook food.
- [minigames.md](systems/minigames.md): server-authoritative pipes and Minesweeper windows with won/lost events, retry limit, window styles, and the arcade cabinet; children cover each game.
- [hacking.md](systems/hacking.md): breaking an entity's access by winning its minigame (unlock, open access, admin log, mood), explosive variant, I.C.E. Breaker.
