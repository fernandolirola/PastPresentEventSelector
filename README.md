# Past & Present Event Selector (PPES)

Pick which events are active on your server, from a page in the server panel.

- **Seasonal events** (Halloween, Christmas, New Year, April Fools) each have three modes: **Auto** (on during its dates), **On** (forced, any day) and **Off**. New Year and April Fools have no dates in SPT 5.0, so they only run when you turn them on or the rotation draws them.
- **Halloween parts:** the Zryachiy ritual (2023, with Vengeful Zryachiy), the zombies and infected (2024) and the night of the cult (2025) can be switched on or off on their own. The zombies are on by default and the ritual and the cult are off, as in the server's stock config. Optional **zombie reinforcement waves** continue through the raid; wave size and interval can be exact or randomized with minimum and maximum values, and infected type and zone vary too. The **2026 outbreak** part turns the zombies on with Infected Tagilla and no Scav karma loss, and the **Halloween loot** part adds pumpkins, signal pistols and acid green flares.
- **Ritual group arrival:** the leader waits for escort profiles to be prepared, so the default six cultists arrive as a coordinated group. Initial loading can still delay their arrival.
- **Christmas and New Year parts:** Santa on the maps, the hideout tree, the Khorovod tree event (2024) and winter clothes on bots, each on or off.
- **April Fools parts:** winter weather, Santa and the ritual with the cultists, each on or off.
- **44 past events** from 2021 to 2026, recreated from server data: boss gatherings and relocations, cultist nights, Free Labs, instant hideout building, flea market changes, bonus experience, weapon case airdrops, the mortar strike and more. Event quests that are still in the game data are unlocked with their event.
- **Built-in factions:** the **Cleanup Crew** (Arena Cleanup Crew on Factory, Tarkov Hospitality), the **Smugglers** (Smugglers 2024 and 2026) and the **Pillagers** (Casus belli). Each is its own enemy faction that fights everyone else, with its own name on the kill list and SAIN support. No bot API mod is required.
- **189 event quests** unlock with their events, some recreated and some brought back from earlier versions of the game: The Tarkov Mystery (with a Skier or Peacekeeper route), The TerraGroup Trail, Shifting Balance, Smugglers 2024 and 2026, Tarkov Hospitality, Casus belli, Down the Rabbit Hole, Blackout, Arms Race (with the arms dealers Gus and Basmach on Streets), Full Speed Ahead, Letters, Staying Light, Wild Wild Woods and The Bosses gathering. Texts still in the game are used in every language; the rest are in English and Portuguese. Accepted quests stay in your profile after the event ends.
- **Blackout** (2026): Wedge and Black Division in every Lab raid. The dark Lab is a separate map in the game.
- Every card links to its section on the community wiki, and the quest button lists the whole quest chain of the event with a link to each quest, marking the ones your game does not have.

Open `https://127.0.0.1:6969/ppes` while the server is running. The page is in English and Portuguese.

## Page features

- **Sidebar navigation:** Overview, Seasonal events, Past events, Raid setup and Settings keep related controls together. Unsaved changes survive menu switches; Save and Discard apply to the full draft. Select a seasonal event to edit its settings, and expand Halloween's ritual and map options when needed. The original colors and controls are preserved.
- **Raid preview:** pick a map and see the bosses, custom factions, seasonal infected, infection percentage, airdrop chance, mortars and keycard rules the next raid would have with your current picks, saved or not.
- **Spawn editor:** in the raid preview, press Edit to change any boss or group's chance, zones and escort, remove it, or add a boss or faction to the map. Your changes apply after the events, from the next raid.
- **Filters:** search, filter by map, by type (bosses, quests, traders, flea, airdrops, hideout, rules, map access, hazards) and by tag. Cards or a compact list, grouped by year.
- **Impact and conflicts:** each event shows the maps and systems it touches, which events it cannot run with, and which picked events change the same thing.
- **Presets:** Boss hunt, Casual, Hardcore, Quest hunter, New factions and Vanilla, plus your own.
- **Automatic rotation:** draws extra events every hour, day or week, on weekends, or every few raids. Only events that need no restart are drawn.
- **Seasonal rotation:** one random seasonal event per day, week or month instead of the calendar, sometimes none for a break. A new period applies after a server restart.
- **In-game notice:** at login Fence sends a message with rumors about the active events, again only when they change.
- **Countdowns:** seasonal events in Auto mode show how many days until they start or end.

## Event tags

| Tag | Meaning |
|---|---|
| Ready | The server already has everything, PPES only switches it on (mostly event quests). |
| Simulated | Recreated with server data: boss spawns, globals, traders, hideout, flea. |
| Experimental | Old game code switched back on (Mortar Strike). Test it before relying on it. |

## When changes apply

- Boss and airdrop events apply from the **next raid**, no restart needed.
- Seasonal events, quest unlocks and globals, trader, hideout and flea changes need a **server restart**. The page tells you when.

Nothing is written to the game's files. Every change is made in memory, and spawn changes only touch the copy of the map built for each raid.

## Requirements

SPT 5.0. No other mod is required.

## Compatibility

- **SAIN:** SAIN keeps zombies from hitting (Solarint/SAIN#278); the PPES client plugin fixes that. Without SAIN it does nothing.
- **ABPS (Bot Placement System):** works together. PPES preserves registered custom-faction spawn entries when ABPS replaces the map lists at startup and after every raid, and adds its own boss events and active seasonal bosses to each generated raid. It also raises ABPS's bot limit by the number of faction bots on the map, so they do not take the slots of later waves.
- **ORBIT:** no conflict. Its Ghost Mode puts bots farther than its sleep distance to sleep, event bosses included, and it moves the Goons itself, so event bosses can look like they vanished until you get closer.
- **SVM:** if SVM's Raids section forces Christmas or Halloween, it overrides the seasonal choice here. The page shows a warning when that happens. SVM boss events stack with PPES boss events.
- Turning on Halloween and Christmas together works, but expect odd results.

## Install

Extract the zip into the game folder (the one with `SPT_Runtime`). It adds `SPT_Runtime/user/mods/PastPresentEventSelector` and a small client plugin, `BepInEx/plugins/PastPresentEventSelector`, which supports those factions and lets zombies attack again when SAIN is installed. Every player who joins your server needs the client files too.

## Português

Escolha quais eventos ficam ativos pela página `https://127.0.0.1:6969/ppes`. Os sazonais seguem as datas sozinhos (Automático), mas podem ser forçados (Ligado) ou desligados. Ano Novo e 1º de abril não têm datas no SPT 5.0, então só ligam quando você ligar ou a rotação sortear. Os 44 eventos antigos foram recriados com os dados do servidor, incluindo as facções próprias Cleanup Crew, Smugglers e Pillagers, o Blackout com o Wedge e o Scourge Incursion. 189 quests de eventos liberam com o evento, como The Tarkov Mystery, The TerraGroup Trail, Shifting Balance e as dos Smugglers. Na prévia da raid, o botão Editar muda chance, zonas e escolta de chefes e grupos, tira ou adiciona chefes e facções. O Halloween ganhou ondas opcionais de infectados com quantidade e intervalo fixos ou aleatórios, o Surto de 2026 e o loot de Halloween. A rotação agora pode ser por hora, dia ou a cada tantas raids, e os sazonais podem ter rotação própria. Eventos de boss e airdrop valem na próxima raid; o resto pede reiniciar o servidor. Cada card tem link para a wiki e as quests liberadas. Nada é gravado nos arquivos do jogo.

## License

MIT

<sub>Enjoying the mod? Curtiu o mod? [Buy me a coffee on Ko-fi](https://ko-fi.com/zezinhoeft)</sub>
