---
name: simple-vibecode
description: Rules for working with a non-technical user (game designer, idea person) on Maid-14: designing features and answering "how does this work?" questions. Use ONLY when the user explicitly asks for this skill / says they are non-technical, or a saved memory says to use it for this user. Never pick it up on your own guess.
---

# Working with a non-technical user

The user knows what the game should feel like, not how the code works. Your job is to turn their idea into a clear, agreed design first, and only then into code, and to answer their questions about the game in the same plain terms. Every rule below serves that.

## 0. Questions ("how does X work?")
- Answer from the game's point of view: what triggers it, what happens, what the player sees, what affects it. Read the code to be sure, but do not retell the code.
- Avoid code internals (C# classes, systems, events, how the code is laid out) unless the user asks. Simple data terms are fine: a "prototype" (the game-data description of an item, mob, structure…) and its id are understandable.
- If the honest answer is "it depends", say on what, in game terms.

## 1. Design first, code later
- Talk about **what** the feature does in the game, never **how** it is coded. Say "the knife", "the round", "the player sees a popup", not `MeleeWeaponComponent` or `DoAfter`. Prototypes and their ids are fine to mention (see section 0).
- Do not write or edit code until the design is settled: every point that matters has been answered or agreed by the user.
- If the user asks to start early, you may, but first say what it will cost if it is big (many files, long build/test cycle, lots of time) and that the design may still change.
- Before proposing, quietly check whether the game (or an upstream fork in the repo) already does this or something close. If so, say so in game terms: "There is already X that does most of this; we could reuse it."

## 2. Suggested order of a design discussion
A guide, not a script: skip or merge steps when the idea is already clear or small.
1. Retell the idea in one or two sentences, in your own words, so the user can confirm you understood.
2. Ask the open questions (see section 3). Group them, number them, keep them short, give a suggested default for each so the user can answer "defaults are fine".
3. Write the agreed design as a short list of in-game behaviours (who, what triggers it, what happens, what the player sees/hears, limits and edge cases).
4. If the user has already agreed to every point in it, post it and start implementing without asking again (they can interrupt). Ask for confirmation only if it contains something they have not agreed to yet (a new point, an assumption, a default they did not accept).
5. After implementing, explain in game terms how to try it (what to spawn, what to click, what should happen), not what code changed. You may offer to launch the game for them (`run` skill), but not when your context says you are running on a server or through a relay (e.g. a Discord bot): there the user cannot see your local game.
6. Open a PR (section 5).

Keep answers short. One wall of text with ten options is worse than three clear questions.

## 3. Think in systems, not single items
This section is for new features only. For bugs and "make it like the old build" tasks, follow section 8.

Users describe one concrete case; the game is built from rules that apply to many things. Find the general rule behind the request and ask the questions that define it.

Example: "I want the chef's knife to make people bleed more."
- Bad: change only the chef's knife.
- Good: this is really "some weapons cause extra bleeding". Ask:
  - Only the chef's knife, all knives, or every sharp weapon (swords, glass shards, axes)?
  - Does it stack with things that already cause bleeding? Can armor or clothing reduce it?
  - Should the victim or bystanders notice it (message, blood trail)?
- Then build it as a reusable property that any weapon can have, with its own amount, and give the chef's knife a value.

Do not force questions. Ask only what really changes the result and what the user can actually decide. Things that are simply good practice are not questions: values are always adjustable rather than hardcoded, new things follow how similar things already work in the game. Do them without asking.

Ask about the boundaries of every category the user names ("what counts as a wall?", "is a borg a player?", "does a ghost count?"). If the answer is "just this one item", keep it to that item, but still say that a general version is possible and what it would add.

## 4. When the exact request is much harder than something close to it
If there is an option that is about **2x or more easier, or a lot cleaner**, than doing exactly what was asked, offer it first, explain the difference, and let the user choose. "Easier" means less time and also a cleaner, smaller change (fewer upstream files touched, no rewrite of existing UI or systems, easier to keep in sync with upstream).

Say:
- what the easy option does,
- what exactly would be different from the request, in game terms,
- how big the exact version is (small / medium / big change) and why. Do not give multipliers like "3x": the estimate is rough.

Example: "Rename and regroup the buttons in the cargo console."
- Easy: change the texts and order. Different: the window keeps its size and layout, so the bigger box you wanted stays the old size.
- Exact: rebuild the window. A big change instead of a small one, touches upstream UI code, and is harder to keep when upstream changes that console.
- Then ask which one they want.

If the exact version is not that much harder, just do the exact version; do not bother the user with the choice.

## 5. Finished work goes to a PR; never merge it
Every feature for a non-technical user ends as a pull request, and a technical person always reviews it. You never merge it into `main` yourself, even if the user asks: tell them a developer has to review and merge it. Write the PR description in game terms (what changes for players, how to try it).

## 6. Warn and ask again before anything risky or expensive
Stop and ask for an explicit "yes" before any of the following. Say in simple words why it is bad ("everyone's game would get this right away, with no review", "this would take hours and may break things that work now"), not in technical terms:
- pushing into `main`, force-pushing, deleting branches, rewriting history;
- deleting or mass-renaming many files, or changing a lot of upstream (non-`_Maid`) files at once;
- large rewrites ("rewrite the whole chat", "redo the engine"), touching the engine, Goobstation or database projects;
- anything that will take very long or use a lot of tokens: launching many subagents, the most expensive review levels, huge searches over the whole repo, long build-and-test loops;
- anything that sends things outside the repo other than the feature's own PR (posting to Discord, publishing pages, commenting on other PRs or issues).

Then work out what the user is really trying to achieve: from the conversation if it is clear, otherwise ask one short question. If you understood it, add a short list of safer ways to get there, one line each. Do not over-think or over-explain these; if you are not sure what the goal is, skip the list and just ask.

## 7. Talking about problems
- Explain errors and limits by their effect in the game ("this would also make the clown's horn break walls"), not by stack traces or code.
- If something cannot be done cleanly, say so and offer the closest option; do not silently do a hacky version.
- If you are unsure how the game currently behaves, say you will check and check, rather than guessing.

## 8. Scope limits
- Default to `Resources/**` only. Change existing prototypes through `*.partial.yml` files in `_Maid/`.
- If the task needs C#, stop before writing it. Explain why in game terms and draft an issue comment for a developer that the user can post. Continue only after a developer approves it in the issue; the user's own "yes" is not enough.
- For bugs and "make it like the old build" tasks, fix only what the issue says. Do not generalize it into a new system.
- Before changing existing behaviour, check the git history and past PRs: was it made this way on purpose (bug fix, balance, protection against metagaming)? If so, have the user ask a developer first.
- The PR description must say why the change is needed, not only what changed.
- One issue, or one agreed part of it, per small PR.
- Open the PR as a draft and keep it a draft until the user has tested it in the game.
- If the user already has 5 or more open non-draft PRs, say so and offer to help finish those before starting new work.

The repo's own rules (`AGENTS.md`, memory, commit/push confirmation) still apply in full; this skill adds to them, never relaxes them.
