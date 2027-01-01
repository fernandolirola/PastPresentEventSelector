"""One-off: moves the quest data from 4.1 to 5.0.

Drops the recreated quests 5.0 ships itself and brings back the event quests 5.0 removed, read from a 4.1 database.
Usage: python -X utf8 port50.py <4.1 SPT_Data> <5.0 SPT_Data>
"""
import json, pathlib, sys

OLD, NEW = (pathlib.Path(p) for p in sys.argv[1:3])
QUESTS = pathlib.Path(__file__).resolve().parents[2] / "Quests"
load = lambda p: json.loads(p.read_text(encoding="utf-8-sig"))

# recreated id -> the id 5.0 uses for the same quest
NATIVE = {
    "f67ddda9789e9e5ab6c9312e": "6a7637fed31fb1191903fc07", "c40f8571e8448ba9790b3168": "6a763a2fce9a947b4d0918a6",
    "81ec022a649f6cd427b051c8": "6a763c7bd31fb1191903fc15", "974a286e0d65fd8b86c45d95": "6a763df2161e4b45b1015663",
    "6a8c52f475b106bfd3bf19f9": "6a763f35ce9a947b4d0918b6", "2631ca0dc33d580829260d7c": "6a76422ae432ba0a190a7fe4",
    "b80a95eed0f78cbfaf553ed9": "6a764462e432ba0a190a7fe9", "6618456cfeb2482a952adbbe": "6a76466e752258ce02073d07",
    "cade27e61e8dcba950c1e002": "6a885ad91006f9d30a0ed61b", "c736f86333db1c901ac91499": "6aba40a15ef26da1360746b8",
    "ca4c53ababc42d7e8e329f6f": "6aba7df2bb9829de330494c7", "a29792ea9bc4faf6443743c9": "6aba7f65443c3da4df01bb3e",
    "4522f9a056378ee7172f3705": "6abb7e59dcebb0efbc0fda7b", "b6758dc59d202bc15b4e9630": "6abb7e434f0ef29f16066d77",
}
# event -> the quests it unlocked on 4.1; the quests that follow them come along
RETIRED = {
    "permanentBossPresence": ["647710905320c660d91c15a5"], "targradTales": ["6863cf925eaeb676d50a9651"],
    "cultistPilgrimage": ["64916da7ad4e722c106f2345"], "mortarStrike": ["66e01aca214f88109006a4b5"],
    "supplyAndDemand": ["66a74c628410476dd65543be"], "armsRace": ["668bcccc167d507eb01a268b"],
    "keyToSalvation": ["6672ec2a2b6f3b71be794cc5"], "hustle": ["6658a15615cbb1b2c6014d5b"],
    "tarkovMystery": ["6603fe74e773dcf3b0099f88"], "ammoShortage": ["655e427b64d09b4122018228"],
    "bossesAndRogues": ["649570491bb4d158bc4d0168", "649567f359eab30d1b7c9585"], "hardcoreMode": ["649af47d717cb30e7e4b5e26"],
    "bloodhounds": ["64764abcd125ab430a14ccb5"], "bandages": ["641dbfd7f43eda9d810d7137"],
    "halloween": ["66e3e2ee2136472d220bcb36", "670404a2ea1caa8f2e0be106", "67190f6c1b3f4964d90d71e9"],
    "christmas": ["675031be899713ccad00060c", "675031d3884e1da4a90b3bc9", "6750320e23fc8fd9cc087d14", "67503247622398376d0b57cd",
                  "675031e1f300496cc4104450", "675031f57775aada6b0f96a1"],
}
# the Black Division mod's roles -> the game's own
ROLES = {"bossWedge": "bossWedgeLab", "blackDivIb": "followerWedgeLab", "blackDivAssault": "pmcBotBlackDiv"}


def after(quest):
    for c in quest["conditions"].get("AvailableForStart") or []:
        if c["conditionType"] == "Quest":
            yield from c["target"] if isinstance(c["target"], list) else [c["target"]]


def ids(node):
    if isinstance(node, dict):
        if isinstance(node.get("id"), str):
            yield node["id"]
        for v in node.values():
            yield from ids(v)
    elif isinstance(node, list):
        for v in node:
            yield from ids(v)


def swap(node, table):
    if isinstance(node, dict):
        return {k: swap(v, table) for k, v in node.items()}
    if isinstance(node, list):
        return [swap(v, table) for v in node]
    return table.get(node, node) if isinstance(node, str) else node


old, new = load(OLD / "database/templates/quests.json"), load(NEW / "database/templates/quests.json")
items = load(NEW / "database/templates/items.json")
quests, meta, texts = (load(QUESTS / f) for f in ("eventQuests.json", "eventQuestMeta.json", "eventLocales.json"))

for gone, native in NATIVE.items():
    assert native in new, native
    quest = quests.pop(gone, None)
    if quest is None:
        continue
    keep = {i for q in quests.values() for i in ids(q["conditions"])}
    drop = {gone, *ids(quest["conditions"])} - keep
    for table in texts.values():
        for key in [k for k in table if k.split(" ")[0] in drop]:
            del table[key]
    meta["requires"].pop(gone, None)
    for event in meta["events"].values():
        if gone in event:
            event.remove(gone)
meta["events"] = {k: v for k, v in meta["events"].items() if v}
meta["swaps"] = [s for s in meta["swaps"] if s["quest"] not in NATIVE]
meta["requires"] = {k: v for k, v in meta["requires"].items() if v not in ("blackdiv", "scourge")}
quests = {k: swap(v, {**NATIVE, **ROLES}) for k, v in quests.items()}

removed = {i for i in old if i not in new}
for event, roots in RETIRED.items():
    chain = list(roots)
    while grown := [i for i in removed if i not in chain and any(p in chain for p in after(old[i]))]:
        chain += sorted(grown)
    for i in chain:
        quest = {k: v for k, v in old[i].items() if v is not None}
        quest.setdefault("QuestName", "")
        quest.update(status=0)
        for key, value in (("progressSource", "eft"), ("rankingModes", []), ("gameModes", []), ("arenaLocations", [])):
            quest.setdefault(key, value)
        for key in ("declinePlayerMessage", "startedMessageText", "acceptPlayerMessage", "completePlayerMessage"):
            quest.setdefault(key, f"{i} {key}")
        quests[i] = quest
        listed = meta["events"].setdefault(event, [])
        if i not in listed:
            listed.append(i)
for language in texts:
    source, current = (load(root / f"database/locales/global/{language}.json") for root in (OLD, NEW))
    wanted = {j for i in quests for j in (i, *ids(quests[i]["conditions"]))}
    for key, value in source.items():
        # quests that kept their texts in the 4.1 game may have lost them on 5.0
        if key.split(" ")[0] in wanted and key not in current:
            texts[language].setdefault(key, value)

for quest in quests.values():
    quest.pop("QuestName", None)
known = set(quests) | set(new)
new_names = load(NEW / "database/locales/global/en.json")
old_names = load(OLD / "database/locales/global/en.json")
for i, quest in quests.items():
    for p in after(quest):
        if p not in known:
            print("missing prerequisite", i, texts["en"].get(f"{i} name"), "->", p, old_names.get(f"{p} name"))
    if not (texts["en"].get(f"{i} name") or new_names.get(f"{i} name")) and i not in meta["aliases"]:
        print("no name", i)
old_items = set(load(OLD / "database/templates/items.json"))
for i in removed & set(quests):
    for t in {x for x in json.dumps(quests[i]).replace('"', " ").split() if len(x) == 24}:
        if t in old_items and t not in items:
            print("item gone", i, t)

for name, data in (("eventQuests.json", quests), ("eventQuestMeta.json", meta), ("eventLocales.json", texts)):
    raw = (QUESTS / name).read_bytes()
    out = json.dumps(data, ensure_ascii=False, indent=1)
    (QUESTS / name).write_bytes(out.replace("\n", "\r\n" if b"\r\n" in raw else "\n").encode())
print(len(quests), "quests;", {k: len(v) for k, v in meta["events"].items()})
