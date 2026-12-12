# Ryutsu

<img src="icon.png" width="72" align="left" hspace="12" vspace="4" alt="Ryutsu icon">

**Paste a shopping list. See the cheapest world for every item. Go buy it.**

Ryutsu is a Dalamud plugin for FFXIV marketboard shopping. It works out what your list costs on
the worlds your character can actually reach, then hands you a route with one click per stop
that travels there and opens the market board.
<br clear="left">

## Install

1. `/xlplugins` → **Settings** → **Experimental** → **Custom Plugin Repositories**
2. Add and enable:
   ```
   https://raw.githubusercontent.com/Jukehere/Ryutsu-Plugin/main/repo.json
   ```
3. Save, wait for the reload, then install **Ryutsu** from `/xlplugins`.

Needs Dalamud API 15, and Lifestream for the travel buttons.

## What it does

- **Paste your list** straight from Teamcraft or any other source — quantities are detected.
- **Items come from your game data**, not a web service, so it works offline and in your
  client's language. Typos and untradable items get flagged instead of quietly costing you gil.
- **Prices come from [Universalis](https://universalis.app/)** — the cheapest listing on each
  world you can reach, with an NQ/HQ toggle and a badge when only the other quality exists.
- **You get a route**, grouped by world, ordered by what actually costs time:
  the world you're on → World Visits → Data Center Travels.
- **Every stop has a Market button.** It asks Lifestream to change world and open that world's
  market board, so the only thing left to do is buy.
- **Price list** on any item shows every listing, sorted, with a filter for worlds out of reach.
- **Saved lists** keep the text, quality and scope for next time.

## Credits

- [Ryutsu](https://github.com/Jukehere/Ryutsu) — the original tool, feature set and exchange tables.
- [Universalis](https://universalis.app/) — market data.
- [ECommons](https://github.com/NightmareXIV/ECommons) and
  [Lifestream](https://github.com/NightmareXIV/Lifestream) — plugin plumbing and travel.

AGPL-3.0-or-later.

---

**AI:** built with AI assistance. It does what this README says; if it doesn't, open an issue.
