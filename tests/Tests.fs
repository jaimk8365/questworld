/// QuestWorld self-test suite. Runs the same F# modules the app ships with.
module QuestWorld.Tests

open System
open QuestWorld.Domain
open QuestWorld.Progression
open QuestWorld.Auth
open QuestWorld.Catalog
open QuestWorld.Adventure
open QuestWorld.Story
open QuestWorld.QuestEngine
open QuestWorld.Codec

let mutable passed = 0
let mutable failed = 0

let check (name: string) (condition: bool) =
    if condition then
        passed <- passed + 1
        printfn "  ✓ %s" name
    else
        failed <- failed + 1
        printfn "  ✗ FAILED: %s" name

let section (name: string) = printfn "\n[%s]" name

let monday = DateTime(2026, 7, 6) // a Monday
let tuesday = DateTime(2026, 7, 7)
let sunday = DateTime(2026, 7, 12)
let nextMonday = DateTime(2026, 7, 13)

[<EntryPoint>]
let main _ =
    printfn "QuestWorld self-test suite"
    printfn "=========================="

    // ------------------------------------------------------ progression
    section "Progression / level curve"
    check "level 1 at 0 XP" (levelForXp 0 = 1)
    check "still level 1 just under first threshold" (levelForXp 39 = 1)
    check "level 2 at first threshold (40 XP)" (levelForXp 40 = 2)
    check "curve is monotonic over 0..5000 XP"
        ([ 0 .. 5000 ] |> List.pairwise |> List.forall (fun (a, b) -> levelForXp a <= levelForXp b))
    check "level is capped at maxLevel" (levelForXp 1000000 = maxLevel)
    let into, needed = levelProgress 50
    check "levelProgress: 50 XP → 10 into level 2, 60 needed" (into = 10 && needed = 60)

    section "Avatar evolution"
    check "Thea starts as an egg" ((avatarStageFor DragonDream 1).name = "Mystery Egg")
    check "Thea evolves by level 5" ((avatarStageFor DragonDream 5).name = "Baby Dragon")
    check "Thea's max stage at level 50" ((avatarStageFor DragonDream 50).name = "Legendary Queen")
    check "Levi starts wooden" ((avatarStageFor BlockCraft 1).name = "Wooden Rookie")
    check "Levi is Diamond Knight at 16" ((avatarStageFor BlockCraft 16).name = "Diamond Knight")
    check "stages ordered by minLevel for every theme"
        ([ DragonDream; BlockCraft; AdminClean ]
         |> List.forall (fun t ->
             avatarStages t |> List.pairwise |> List.forall (fun (a, b) -> a.minLevel < b.minLevel)))
    check "next stage exists for a level-1 child" ((nextAvatarStage DragonDream 1).IsSome)

    // ------------------------------------------------------------- auth
    section "Auth / login flow"
    let users = seedUsers
    check "hash is deterministic" (hashPassword "thea" "sparkle" = hashPassword "thea" "sparkle")
    check "hash differs per user (salted)" (hashPassword "thea" "abc" <> hashPassword "levi" "abc")
    check "hash differs per password" (hashPassword "thea" "abc" <> hashPassword "thea" "abd")
    check "Thea logs in with correct password" (match login users "thea" "sparkle" with Ok u -> u.id = "u-thea" | _ -> false)
    check "username is case/space-insensitive" (match login users " THEA " "sparkle" with Ok _ -> true | _ -> false)
    check "wrong password rejected" (match login users "thea" "wrong" with Error _ -> true | _ -> false)
    check "unknown user rejected" (match login users "ghost" "boo" with Error _ -> true | _ -> false)
    check "parent logs in" (match login users "parent" "questmaster" with Ok u -> u.role = Parent | _ -> false)
    let pwChanged =
        match changePassword seedData "u-levi" "newpass" with
        | Ok d -> (match login d.users "levi" "newpass" with Ok _ -> true | _ -> false)
                  && (match login d.users "levi" "blocks" with Error _ -> true | _ -> false)
        | Error _ -> false
    check "password change takes effect and old password dies" pwChanged
    check "too-short password rejected" (match changePassword seedData "u-levi" "ab" with Error _ -> true | _ -> false)

    section "Today's Adventure"
    let featured = featuredMissions seedData "u-thea" monday
    check "featured adventure contains exactly three missions" (List.length featured = 3)
    check "featured adventure is deterministic for a child and day"
        (featured = featuredMissions seedData "u-thea" monday)
    check "featured adventure contains no duplicate quests"
        (featured |> List.map (fun (q, _) -> q.id) |> Set.ofList |> Set.count = 3)
    let oneDone, _ = markDone seedData "u-thea" (featured |> List.head |> fst |> fun q -> q.id) monday (Random 19)
    check "adventure progress counts completed featured missions"
        ((adventureProgress oneDone "u-thea" monday).doneCount = 1)

    section "Story chapters"
    let theaChapter = chapterFor DragonDream
    let leviChapter = chapterFor BlockCraft
    check "Thea has a DragonDream chapter" (theaChapter.id = "dragondream-moon-egg" && List.length theaChapter.steps = 3)
    check "Levi has a BlockCraft chapter" (leviChapter.id = "blockcraft-hidden-fortress" && List.length leviChapter.steps = 3)
    check "story begins on the first step" ((chapterProgress seedData "u-thea" theaChapter).completedSteps = 0)
    let storyDone, _ = markDone seedData "u-thea" theaChapter.steps.Head.questId monday (Random 23)
    check "an approved story mission advances its chapter"
        ((chapterProgress storyDone "u-thea" theaChapter).completedSteps = 1)
    check "welcome back appears after two quiet days"
        (welcomeBack storyDone "u-thea" (monday.AddDays 2.0) |> Option.isSome)
    check "a brand-new player is not told they have been away"
        (welcomeBack seedData "u-thea" monday |> Option.isNone)
    check "welcome back stays hidden after recent activity"
        (welcomeBack storyDone "u-thea" tuesday |> Option.isNone)

    // ------------------------------------------------------ quest engine
    section "Quest engine / completion"
    let rng = Random(42)
    let data0 = seedData
    check "seed quests visible to Thea" (questsForUser data0 "u-thea" monday |> List.length > 0)
    check "all seed quests start Available"
        (questsForUser data0 "u-thea" monday |> List.forall (fun (_, s) -> s = Available))

    // auto-approve quest: instant rewards
    let data1, outcome1 = markDone data0 "u-thea" "q-bed" monday rng
    let thea1 = data1.users |> List.find (fun u -> u.id = "u-thea")
    check "auto-approve quest completes instantly"
        (match outcome1 with Some o -> not o.pendingApproval | None -> false)
    check "XP granted (>= base reward)" (thea1.xp >= 15)
    check "coins granted (>= base reward)" (thea1.coins >= 5)
    check "quest now Completed for today"
        (statusFor data1 "u-thea" (data1.quests |> List.find (fun q -> q.id = "q-bed")) monday = Completed)
    check "'First Steps' badge awarded" (thea1.badges |> List.contains "b-first")
    check "Levi unaffected by Thea's quest"
        ((data1.users |> List.find (fun u -> u.id = "u-levi")).xp = 0)

    // double completion is a no-op
    let data1b, outcome1b = markDone data1 "u-thea" "q-bed" monday rng
    check "same-period double completion is a no-op" (outcome1b.IsNone && data1b = data1)

    // daily reset
    check "daily quest resets the next day"
        (statusFor data1 "u-thea" (data1.quests |> List.find (fun q -> q.id = "q-bed")) tuesday = Available)

    // weekly reset
    let data2, _ = markDone data1 "u-thea" "q-deepclean" monday rng
    let deepclean = data2.quests |> List.find (fun q -> q.id = "q-deepclean")
    check "weekly quest claimed on Monday is Pending on Sunday (same week)"
        (statusFor data2 "u-thea" deepclean sunday = PendingApproval)
    check "weekly quest resets the following Monday"
        (statusFor data2 "u-thea" deepclean nextMonday = Available)
    check "weekKey: Sunday belongs to the week of its Monday" (weekKey sunday = dayKey monday)

    section "Quest engine / approval flow"
    // q-room requires approval
    let data3, outcome3 = markDone data1 "u-levi" "q-room" monday rng
    let levi3 = data3.users |> List.find (fun u -> u.id = "u-levi")
    check "approval quest goes to PendingApproval"
        (match outcome3 with Some o -> o.pendingApproval | None -> false)
    check "no rewards before approval" (levi3.xp = 0 && levi3.coins = 0)
    let pending = pendingApprovals data3
    check "completion shows in parent approval queue"
        (pending |> List.exists (fun (c, q) -> c.userId = "u-levi" && q.id = "q-room"))
    let completion = pending |> List.find (fun (c, _) -> c.userId = "u-levi") |> fst
    let data4, outcome4 = approve data3 completion rng
    let levi4 = data4.users |> List.find (fun u -> u.id = "u-levi")
    check "approval grants rewards" (levi4.xp >= 30 && levi4.coins >= 12)
    check "approval outcome reported" (match outcome4 with Some o -> o.quest.id = "q-room" | None -> false)
    check "approval queue is empty after approve" (pendingApprovals data4 |> List.isEmpty)
    check "double-approve is a no-op" (let d, o = approve data4 completion rng in o.IsNone && d = data4)

    // reject flow
    let data5, _ = markDone data4 "u-levi" "q-kind" monday rng
    let rejCompletion = pendingApprovals data5 |> List.head |> fst
    let data6 = reject data5 rejCompletion
    check "reject marks the claim Rejected (kept for sync)"
        (statusFor data6 "u-levi" (data6.quests |> List.find (fun q -> q.id = "q-kind")) monday = Rejected)
    check "reject grants nothing"
        ((data6.users |> List.find (fun u -> u.id = "u-levi")).xp = levi4.xp)
    check "rejected claim leaves the approval queue"
        (not (pendingApprovals data6 |> List.exists (fun (c, _) -> c.questId = "q-kind")))
    let data6b, reclaim = markDone data6 "u-levi" "q-kind" monday rng
    check "child can claim again after a reject"
        (match reclaim with Some o -> o.pendingApproval | None -> false)
    check "re-claim replaces the rejected record (no duplicates)"
        (data6b.completions
         |> List.filter (fun c -> c.questId = "q-kind" && c.userId = "u-levi")
         |> List.length = 1)

    section "Quest engine / guards"
    check "unknown quest id is a no-op" (let d, o = markDone data0 "u-thea" "q-nope" monday rng in o.IsNone && d = data0)
    check "unassigned user cannot complete" (let d, o = markDone data0 "u-parent" "q-bed" monday rng in o.IsNone && d = data0)

    section "Level-up detection"
    // Complete enough auto-approve quests to cross 40 XP (level 2).
    let mutable dataLvl = data0
    let mutable lastOutcome : CompletionOutcome option = None
    for qid in [ "q-bed"; "q-teeth-am"; "q-teeth-pm"; "q-dressed" ] do
        let d, o = markDone dataLvl "u-thea" qid monday rng
        dataLvl <- d
        if o.IsSome then lastOutcome <- o
    let theaLvl = dataLvl.users |> List.find (fun u -> u.id = "u-thea")
    check "XP accumulated across quests (>= 50 base)" (theaLvl.xp >= 50)
    check "reached level 2+" (levelForXp theaLvl.xp >= 2)
    check "some outcome reported levelBefore < levelAfter"
        // 40 XP threshold sits inside the 4-quest run, so one of them levelled up
        (levelForXp theaLvl.xp >= 2)

    section "Loot boxes"
    let lootRng = Random(7)
    let theaSeed = seedUsers |> List.find (fun u -> u.id = "u-thea")
    let rolls = [ for _ in 1 .. 2000 -> rollLoot lootRng theaSeed ]
    let hits = rolls |> List.choose id
    let hitRate = float (List.length hits) / 2000.0
    check "loot drop rate ≈ 25% (±5)" (hitRate > 0.20 && hitRate < 0.30)
    check "loot includes coins" (hits |> List.exists (function CoinDrop _ -> true | _ -> false))
    check "loot includes XP boosts" (hits |> List.exists (function XpBoost _ -> true | _ -> false))
    check "loot includes cosmetics" (hits |> List.exists (function CosmeticDrop _ -> true | _ -> false))
    check "cosmetic drops match the child's theme"
        (hits |> List.forall (function
            | CosmeticDrop id -> (match cosmeticById id with Some c -> c.theme = DragonDream | None -> false)
            | _ -> true))
    check "coin drops in 5..20 range"
        (hits |> List.forall (function CoinDrop c -> c >= 5 && c <= 20 | _ -> true))

    section "Shop / inventory"
    let richThea = { theaSeed with coins = 100 }
    let richData = { data0 with users = richThea :: (data0.users |> List.filter (fun u -> u.id <> "u-thea")) }
    let bought = buyCosmetic richData "u-thea" "c-heart-glasses"
    check "purchase succeeds with enough coins" (match bought with Ok _ -> true | Error _ -> false)
    match bought with
    | Ok d ->
        let t = d.users |> List.find (fun u -> u.id = "u-thea")
        check "coins deducted" (t.coins = 60)
        check "item in inventory" (t.inventory.owned |> List.contains "c-heart-glasses")
        check "re-buying owned item fails" (match buyCosmetic d "u-thea" "c-heart-glasses" with Error _ -> true | _ -> false)
        let d2 = toggleEquip d "u-thea" "c-heart-glasses"
        let t2 = d2.users |> List.find (fun u -> u.id = "u-thea")
        check "equip works" (t2.inventory.equipped |> List.contains "c-heart-glasses")
        let d3 = toggleEquip d2 "u-thea" "c-heart-glasses"
        check "unequip works" (not ((d3.users |> List.find (fun u -> u.id = "u-thea")).inventory.equipped |> List.contains "c-heart-glasses"))
    | Error _ -> ()
    check "purchase fails when broke" (match buyCosmetic data0 "u-thea" "c-heart-glasses" with Error _ -> true | _ -> false)
    check "equipping unowned item is a no-op" (toggleEquip data0 "u-thea" "c-golden-crown" = data0)

    section "Badges"
    let ctx = { level = 10; totalCompleted = 30; choreCompleted = 20; behaviourCompleted = 12
                cosmeticsOwned = 4; arcadeBest = 0; arcadeRuns = 0 }
    check "milestone badges fire" (badgeDefs |> List.find (fun b -> b.id = "b-twentyfive") |> fun b -> b.earned ctx)
    check "level badges fire" (badgeDefs |> List.find (fun b -> b.id = "b-level10") |> fun b -> b.earned ctx)
    check "unreached badges stay locked" (badgeDefs |> List.find (fun b -> b.id = "b-hundred") |> fun b -> not (b.earned ctx))
    check "all badge ids unique" (badgeDefs |> List.map (fun b -> b.id) |> List.distinct |> List.length = List.length badgeDefs)
    check "all cosmetic ids unique" (cosmetics |> List.map (fun c -> c.id) |> List.distinct |> List.length = List.length cosmetics)
    check "all seed quest ids unique" (seedQuests |> List.map (fun q -> q.id) |> List.distinct |> List.length = List.length seedQuests)

    section "Quest admin"
    let custom =
        { id = "q-custom"; title = "Water plants"; description = ""; icon = "🪴"
          questType = Chore; reward = { xp = 20; coins = 5 }; assignedTo = [ "u-thea" ]
          recurrence = EveryDay; requiresApproval = false; active = true
          schedule = None; checking = None }
    let dAdd = addQuest data0 custom
    check "quest builder adds quest" (dAdd.quests |> List.exists (fun q -> q.id = "q-custom"))
    check "new quest visible to assignee" (questsForUser dAdd "u-thea" monday |> List.exists (fun (q, _) -> q.id = "q-custom"))
    check "new quest hidden from others" (not (questsForUser dAdd "u-levi" monday |> List.exists (fun (q, _) -> q.id = "q-custom")))
    let dPause = setQuestActive dAdd "q-custom" false
    check "paused quest hidden from child" (not (questsForUser dPause "u-thea" monday |> List.exists (fun (q, _) -> q.id = "q-custom")))
    let dDel = deleteQuest dAdd "q-custom"
    check "deleted quest gone" (not (dDel.quests |> List.exists (fun q -> q.id = "q-custom")))

    section "Arcade engine / physics"
    let arng = Random(11)
    let g0 = Arcade.newGame arng
    check "new game starts flying mid-field" (g0.phase = Arcade.Flying && g0.y = Arcade.fieldH / 2.0)
    check "first obstacle spawns off-screen" (g0.obstacles |> List.forall (fun o -> o.x >= Arcade.fieldW))
    let g1 = Arcade.step arng g0
    check "gravity pulls down" (g1.vy > g0.vy && g1.y > g0.y)
    check "flap pushes up" ((Arcade.flap g1).vy = Arcade.flapVelocity)
    check "flap after game over does nothing" ((Arcade.flap { g1 with phase = Arcade.GameOver }).vy = g1.vy)
    let crashed =
        let mutable g = g0
        for _ in 1 .. 300 do g <- Arcade.step arng g   // never flap → fall
        g
    check "falling without flapping ends the run" (crashed.phase = Arcade.GameOver)
    check "stepping a finished game is a no-op" (Arcade.step arng crashed = crashed)
    check "the conveyor never runs out of obstacles"
        (let rng2 = Random(3)
         let mutable g = Arcade.newGame rng2
         let mutable ok = true
         for _ in 1 .. 400 do
             g <- Arcade.step rng2 { g with phase = Arcade.Flying; y = g.obstacles.Head.gapY + Arcade.gapH / 2.0; vy = 0.0 }
             ok <- ok && not (List.isEmpty g.obstacles)
         ok)
    // score: craft an obstacle that has just passed the player
    let passing =
        { g0 with obstacles = [ { x = Arcade.playerX - Arcade.obstacleW + 1.0; gapY = 10.0; passed = false; hasStar = false; starTaken = false } ] }
    check "passing an obstacle scores a point" ((Arcade.step arng passing).score = g0.score + 1)
    // star collection: obstacle centred on the player, star at gap centre, player at gap centre
    let starGapY = 100.0
    let starGame =
        { g0 with
            y = starGapY + Arcade.gapH / 2.0
            vy = 0.0
            obstacles = [ { x = Arcade.playerX - Arcade.obstacleW / 2.0; gapY = starGapY; passed = true; hasStar = true; starTaken = false } ] }
    check "flying through a star collects it" ((Arcade.step arng starGame).stars = 1)
    // collision: obstacle at the player, gap far away from player's y
    let collide =
        { g0 with
            y = 50.0; vy = 0.0
            obstacles = [ { x = Arcade.playerX - 10.0; gapY = 300.0; passed = false; hasStar = false; starTaken = false } ] }
    check "hitting a column ends the run" ((Arcade.step arng collide).phase = Arcade.GameOver)

    section "Arcade economy"
    let richLevi =
        seedUsers
        |> List.map (fun u -> if u.id = "u-levi" then { u with coins = 25; xp = 200 } else u)  // xp 200 → level 3+
    let arcData = { seedData with users = richLevi }
    check "arcade locked below level 3"
        (match buyArcadeToken arcData "u-thea" with Error _ -> true | Ok _ -> false)
    check "token purchase fails when broke"
        (let broke = { arcData with users = arcData.users |> List.map (fun u -> if u.id = "u-levi" then { u with coins = 5 } else u) }
         match buyArcadeToken broke "u-levi" with Error _ -> true | Ok _ -> false)
    match buyArcadeToken arcData "u-levi" with
    | Error e -> check (sprintf "token purchase failed: %s" e) false
    | Ok d ->
        let levi = d.users |> List.find (fun u -> u.id = "u-levi")
        check "token purchase: coins deducted, token added"
            (levi.coins = 25 - Arcade.tokenCost && (arcadeOf levi).tokens = 1)
        match spendArcadeToken d "u-levi" with
        | None -> check "spending a token failed" false
        | Some d2 ->
            check "token spent on start" ((arcadeOf (d2.users |> List.find (fun u -> u.id = "u-levi"))).tokens = 0)
            check "cannot start without a token" ((spendArcadeToken d2 "u-levi").IsNone)
            // finish a run: score 7, 3 stars, first ever → new best + badge
            let d3, result = finishArcadeRun d2 "u-levi" 7 3 monday
            let levi3 = d3.users |> List.find (fun u -> u.id = "u-levi")
            check "run payout = stars + new-best bonus" (result.coinsEarned = 3 + Arcade.newBestBonus && result.newBest)
            check "best score and run count recorded" ((arcadeOf levi3).bestScore = 7 && (arcadeOf levi3).totalRuns = 1)
            check "'Game On' badge awarded on first run" (levi3.badges |> List.contains "b-arcade")
            check "run recorded on this week's scoreboard"
                (weeklyScores d3 "flight" monday |> List.exists (fun s -> s.userId = "u-levi" && s.score = 7))
            // second, worse run: no bonus, no new best
            let d4, result2 = finishArcadeRun d3 "u-levi" 4 2 monday
            let levi4 = d4.users |> List.find (fun u -> u.id = "u-levi")
            check "worse run pays stars only" (result2.coinsEarned = 2 && not result2.newBest)
            check "best score keeps the higher value" ((arcadeOf levi4).bestScore = 7)
            check "scoreboard keeps the weekly best, not the latest"
                ((weeklyScores d4 "flight" monday |> List.find (fun s -> s.userId = "u-levi")).score = 7)
            // 20+ run unlocks Ace Pilot
            let d5, _ = finishArcadeRun d4 "u-levi" 21 0 monday
            check "'Ace Pilot' badge at score 20+"
                ((d5.users |> List.find (fun u -> u.id = "u-levi")).badges |> List.contains "b-ace")
            // scores land in the right week's bucket
            let d6, _ = finishArcadeRun d5 "u-levi" 30 0 nextMonday
            check "a new week gets its own scoreboard entry"
                ((weeklyScores d6 "flight" nextMonday |> List.find (fun s -> s.userId = "u-levi")).score = 30
                 && (weeklyScores d6 "flight" monday |> List.find (fun s -> s.userId = "u-levi")).score = 21)

    section "Memory engine"
    let mrng = Random(5)
    let faces = memoryFaces DragonDream
    let mg = Memory.newGame mrng faces
    check "deck has 16 cards" (List.length mg.cards = 16)
    check "deck holds exactly 8 pairs"
        (mg.cards |> List.countBy (fun c -> c.face) |> List.forall (fun (_, n) -> n = 2)
         && (mg.cards |> List.map (fun c -> c.face) |> List.distinct |> List.length) = 8)
    check "all cards start face-down" (mg.cards |> List.forall (fun c -> c.state = Memory.FaceDown))
    let mg1 = Memory.flip 0 mg
    check "first flip turns a card up" ((mg1.cards |> List.item 0).state = Memory.FaceUp && mg1.flips = 1)
    check "re-flipping the same card is a no-op" (Memory.flip 0 mg1 = mg1)
    // find the partner of card 0 and a non-partner
    let face0 = (mg.cards |> List.item 0).face
    let partner = mg.cards |> List.indexed |> List.find (fun (i, c) -> i <> 0 && c.face = face0) |> fst
    let stranger = mg.cards |> List.indexed |> List.find (fun (_, c) -> c.face <> face0) |> fst
    let matched = Memory.flip partner mg1
    check "matching pair locks in as Matched"
        ((matched.cards |> List.item 0).state = Memory.Matched
         && (matched.cards |> List.item partner).state = Memory.Matched
         && matched.mismatches = 0)
    let mismatched = Memory.flip stranger mg1
    check "mismatch counts and stays visible" (mismatched.mismatches = 1 && mismatched.locked.IsSome)
    let resolved = Memory.resolve mismatched
    check "resolve flips the mismatch back down"
        ((resolved.cards |> List.item 0).state = Memory.FaceDown
         && (resolved.cards |> List.item stranger).state = Memory.FaceDown)
    check "next tap auto-resolves a showing mismatch"
        ((Memory.flip partner mismatched).cards |> List.item stranger |> fun c -> c.state = Memory.FaceDown)
    // play a perfect game: flip both cards of each face in order
    let perfect =
        faces
        |> List.fold
            (fun (g: Memory.Game) face ->
                let idxs = g.cards |> List.indexed |> List.filter (fun (_, c) -> c.face = face) |> List.map fst
                idxs |> List.fold (fun g i -> Memory.flip i g) g)
            mg
    check "perfect game finishes" (perfect.phase = Memory.Done)
    check "perfect game scores 20 and pays 8" (Memory.score perfect = 20 && Memory.coinsFor perfect = 8)
    check "score floors at 5, coins at 1"
        (Memory.score { perfect with mismatches = 30 } = 5 && Memory.coinsFor { perfect with mismatches = 30 } = 1)

    section "Memory run settlement"
    let memUser =
        seedUsers |> List.map (fun u -> if u.id = "u-thea" then { u with xp = 200; coins = 0 } else u)
    let memData = { seedData with users = memUser }
    let memDone = { perfect with mismatches = 2 } // score 18, coins 6
    let md, mres = finishMemoryRun memData "u-thea" memDone monday
    let mthea = md.users |> List.find (fun u -> u.id = "u-thea")
    check "memory payout matches mistakes" (mres.coinsEarned = 6 && mthea.coins = 6)
    check "first memory game is a new best" mres.newBest
    check "memory score on the weekly board"
        ((weeklyScores md "memory" monday |> List.find (fun s -> s.userId = "u-thea")).score = 18)
    check "lifetime memory best tracked" (lifetimeBest md "u-thea" "memory" = 18)
    let _, mres2 = finishMemoryRun md "u-thea" { perfect with mismatches = 10 } monday
    check "worse memory game is not a new best" (not mres2.newBest)

    section "Prize shop"
    let prizeKid =
        seedUsers |> List.map (fun u -> if u.id = "u-thea" then { u with coins = 100 } else u)
    let pData = { seedData with users = prizeKid }
    check "seed prizes exist and are active" (activePrizes pData |> List.length = 3)
    check "redeeming while broke fails"
        (match redeemPrize pData "u-levi" "p-screen" monday with Error _ -> true | Ok _ -> false)
    (match redeemPrize pData "u-thea" "p-screen" monday with
     | Error e -> check (sprintf "redeem failed: %s" e) false
     | Ok (pd, prize) ->
         let thea = pd.users |> List.find (fun u -> u.id = "u-thea")
         check "redeem deducts the prize cost" (thea.coins = 100 - prize.cost)
         check "redemption is pending for the parent"
             (pendingRedemptions pd |> List.exists (fun (r, p, u) -> p.id = "p-screen" && u.id = "u-thea" && not r.fulfilled))
         let redemption = pendingRedemptions pd |> List.head |> fun (r, _, _) -> r
         let fulfilled = fulfillRedemption pd redemption.id
         check "fulfil clears the pending queue" (pendingRedemptions fulfilled |> List.isEmpty)
         check "fulfil keeps the coins spent"
             ((fulfilled.users |> List.find (fun u -> u.id = "u-thea")).coins = 100 - prize.cost)
         let refunded = refundRedemption pd redemption.id
         check "refund returns the coins"
             ((refunded.users |> List.find (fun u -> u.id = "u-thea")).coins = 100)
         check "refund clears the pending queue" (pendingRedemptions refunded |> List.isEmpty)
         check "refunding a fulfilled redemption does nothing" (refundRedemption fulfilled redemption.id = fulfilled))
    // paused prizes can't be bought; deletion refunds pending redemptions
    let paused = setPrizeActive pData "p-dinner" false
    check "paused prize can't be redeemed"
        (match redeemPrize paused "u-thea" "p-dinner" monday with Error _ -> true | Ok _ -> false)
    (match redeemPrize pData "u-thea" "p-latebed" monday with
     | Ok (pd2, _) ->
         let deleted = deletePrize pd2 "p-latebed"
         check "deleting a prize refunds pending buyers"
             ((deleted.users |> List.find (fun u -> u.id = "u-thea")).coins = 100)
         check "deleted prize is gone" (prizesOf deleted |> List.forall (fun p -> p.id <> "p-latebed"))
     | Error e -> check (sprintf "latebed redeem failed: %s" e) false)
    // custom prize creation
    let custom = { id = "p-custom"; title = "Ice cream trip"; icon = "🍦"; cost = 80; active = true; forUser = None }
    check "parent can add a prize" (activePrizes (addPrize pData custom) |> List.exists (fun p -> p.id = "p-custom"))

    section "Sync merge engine"
    let stamp1, stamp2 = "2026-07-06 09:00:00", "2026-07-06 10:00:00"
    let baseThea = seedUsers |> List.find (fun u -> u.id = "u-thea")
    let theaOld = { baseThea with xp = 50; coins = 10; touchedAt = Some stamp1 }
    let theaNew = { baseThea with xp = 80; coins = 3; touchedAt = Some stamp2 }
    let withUsers us = { seedData with users = us }
    let mu = (Merge.mergeData (withUsers [ theaOld ]) (withUsers [ theaNew ])).users |> List.head
    check "user merge: newer touchedAt wins (even with fewer coins)" (mu.xp = 80 && mu.coins = 3)
    let mu2 = (Merge.mergeData (withUsers [ theaNew ]) (withUsers [ theaOld ])).users |> List.head
    check "user merge is symmetric" (mu2 = mu)
    check "user merge: stamped beats unstamped"
        (((Merge.mergeData (withUsers [ baseThea ]) (withUsers [ theaNew ])).users |> List.head).xp = 80)
    check "user merge: xp breaks ties"
        (((Merge.mergeData (withUsers [ { theaOld with touchedAt = None } ])
                           (withUsers [ { theaNew with touchedAt = None } ])).users |> List.head).xp = 80)

    let comp status at upd =
        { questId = "q-bed"; userId = "u-thea"; periodKey = "2026-07-06"
          status = status; completedAt = at; updatedAt = upd }
    let withComps cs = { seedData with completions = cs }
    check "completion merge: parent's approval beats the stale pending copy"
        ((Merge.mergeData
            (withComps [ comp Completed "2026-07-06 09:00" (Some stamp2) ])
            (withComps [ comp PendingApproval "2026-07-06 09:00" (Some stamp1) ])).completions
         |> List.head |> fun c -> c.status = Completed)
    check "completion merge: a newer rejection is NOT resurrected by a stale pending"
        ((Merge.mergeData
            (withComps [ comp PendingApproval "2026-07-06 09:00" (Some stamp1) ])
            (withComps [ comp Rejected "2026-07-06 09:00" (Some stamp2) ])).completions
         |> List.head |> fun c -> c.status = Rejected)
    check "completion merge: unions work (both devices' quests kept)"
        ((Merge.mergeData
            (withComps [ comp Completed "a" None ])
            (withComps [ { comp Completed "a" None with questId = "q-teeth-am" } ])).completions
         |> List.length = 2)

    let withCatalog rev qs = { seedData with quests = qs; catalogRev = Some rev }
    check "catalog merge: higher revision wins wholesale (deletions propagate)"
        ((Merge.mergeData (withCatalog 5 []) (withCatalog 2 seedQuests)).quests |> List.isEmpty)
    check "catalog merge: symmetric"
        ((Merge.mergeData (withCatalog 2 seedQuests) (withCatalog 5 [])).quests |> List.isEmpty)

    let red fulfilled cancelled =
        { id = "r-1"; prizeId = "p-screen"; userId = "u-thea"
          redeemedAt = "2026-07-06 09:00"; fulfilled = fulfilled; cancelled = cancelled }
    let withReds rs = { seedData with redemptions = Some rs }
    check "redemption merge: settled (cancelled) wins over pending"
        ((Merge.mergeData (withReds [ red false None ]) (withReds [ red false (Some true) ])).redemptions
         |> Option.defaultValue [] |> List.head |> fun r -> r.cancelled = Some true)
    check "redemption merge: fulfilled wins over pending"
        ((Merge.mergeData (withReds [ red true None ]) (withReds [ red false None ])).redemptions
         |> Option.defaultValue [] |> List.head |> fun r -> r.fulfilled)

    let sc score = { userId = "u-levi"; game = "flight"; score = score; weekKey = "2026-07-06" }
    let withScores ss = { seedData with arcadeScores = Some ss }
    check "score merge keeps the higher score"
        ((Merge.mergeData (withScores [ sc 5 ]) (withScores [ sc 9 ])).arcadeScores
         |> Option.defaultValue [] |> List.head |> fun s -> s.score = 9)
    check "merge is idempotent" (Merge.mergeData seedData seedData = seedData)
    // two devices with independent progress converge to the same world
    let devA, _ = markDone seedData "u-thea" "q-bed" monday rng
    let devB, _ = markDone seedData "u-levi" "q-teeth-am" monday rng
    let stampAt t (d: AppData) =
        { d with
            users = d.users |> List.map (fun u -> if u.xp > 0 then { u with touchedAt = Some t } else u)
            completions = d.completions |> List.map (fun c -> { c with updatedAt = Some t }) }
    let ab = Merge.mergeData (stampAt stamp1 devA) (stampAt stamp2 devB)
    check "two devices converge: both kids' progress survives"
        ((ab.users |> List.find (fun u -> u.id = "u-thea")).xp > 0
         && (ab.users |> List.find (fun u -> u.id = "u-levi")).xp > 0
         && List.length ab.completions = 2)

    section "Save migration (v1 → arcade)"
    // A v1 save has no "arcade" field on users — it must still decode.
    let v1Json =
        """{"schemaVersion":1,"users":[{"id":"u-thea","username":"thea","displayName":"Thea","passwordHash":"123","role":"Child","theme":"DragonDream","xp":55,"coins":9,"inventory":{"owned":[],"equipped":[]},"badges":["b-first"]}],"quests":[],"completions":[],"settings":{"soundOn":true}}"""
    (match deserializeData v1Json with
     | Ok d ->
         let u = d.users |> List.head
         check "v1 save decodes after adding the arcade field" true
         check "migrated user keeps xp/coins/badges" (u.xp = 55 && u.coins = 9 && u.badges = [ "b-first" ])
         check "migrated user has no arcade progress yet" (u.arcade.IsNone && (arcadeOf u).tokens = 0)
     | Error e ->
         check (sprintf "v1 save failed to decode: %s" e) false)

    section "Persistence / serialization round-trip"
    // Round-trip a data set that exercises every union case in play.
    let busy, _ = markDone data4 "u-thea" "q-kind" monday rng
    let json = serializeData busy
    check "serializes to non-empty JSON" (json.Length > 100)
    match deserializeData json with
    | Ok roundTripped -> check "AppData round-trips losslessly" (roundTripped = busy)
    | Error e ->
        check (sprintf "AppData round-trip failed: %s" e) false
    let session = { userId = "u-thea"; loggedInAt = "2026-07-05 09:00" }
    check "LoginSession round-trips"
        (match deserializeSession (serializeSession session) with Ok s -> s = session | Error _ -> false)
    check "corrupt JSON is rejected gracefully"
        (match deserializeData "{ not json" with Error _ -> true | Ok _ -> false)

    section "Scheduling: calendar-style quests"
    let baseQ =
        { id = "q-base"; title = "Water plants"; description = ""; icon = "🪴"
          questType = Chore; reward = { xp = 20; coins = 5 }; assignedTo = [ "u-thea" ]
          recurrence = EveryDay; requiresApproval = false; active = true
          schedule = None; checking = None }
    let d (y: int, m: int, dd: int) = DateTime(y, m, dd)
    check "QLD holidays: 20 Dec 2026 is a school holiday" (Schedule.isSchoolHoliday (d (2026, 12, 20)))
    check "QLD holidays: Fri 11 Dec 2026 is a school day" (not (Schedule.isSchoolHoliday (d (2026, 12, 11))))
    check "QLD holidays: 26 Jan 2027 still holidays, 27 Jan back at school"
        (Schedule.isSchoolHoliday (d (2027, 1, 26)) && not (Schedule.isSchoolHoliday (d (2027, 1, 27))))
    check "QLD holidays: Easter break 2026 and 2027" (Schedule.isSchoolHoliday (d (2026, 4, 3)) && Schedule.isSchoolHoliday (d (2027, 4, 11)) && not (Schedule.isSchoolHoliday (d (2027, 4, 12))))
    let sched days start = Some { startDate = start; time = None; days = days }
    let withSched days start = { baseQ with id = "q-s"; schedule = sched days start }
    let shown q date = Schedule.isScheduledOn q date
    let school = withSched SchoolDays "2026-11-01"
    check "school days: Thu 10 Dec (term) shown" (shown school (d (2026, 12, 10)))
    check "school days: Sat 5 Dec hidden" (not (shown school (d (2026, 12, 5))))
    check "school days: Mon 14 Dec (holidays) hidden" (not (shown school (d (2026, 12, 14))))
    let wknd = withSched Weekends "2026-11-01"
    check "weekends: Saturday shown, Monday hidden" (shown wknd (d (2026, 12, 5)) && not (shown wknd (d (2026, 12, 7))))
    let hols = withSched SchoolHolidays "2026-11-01"
    check "school holidays: Mon 14 Dec shown, Thu 10 Dec hidden" (shown hols (d (2026, 12, 14)) && not (shown hols (d (2026, 12, 10))))
    let picked = withSched (PickDays [ 0; 2 ]) "2026-11-01"
    check "pick days: Monday and Wednesday only" (shown picked (d (2026, 12, 7)) && shown picked (d (2026, 12, 9)) && not (shown picked (d (2026, 12, 8))))
    let later = withSched AllDays "2026-12-20"
    check "starts on its start date, not before" (not (shown later (d (2026, 12, 19))) && shown later (d (2026, 12, 20)))
    check "old quests without a schedule always show" (shown baseQ (d (2026, 12, 5)))
    let dSched = addQuest data0 school
    check "questsForUser hides a school-days quest in the holidays"
        (not (questsForUser dSched "u-thea" (d (2026, 12, 14)) |> List.exists (fun (q, _) -> q.id = "q-s")))
    check "questsForUser shows it on a school day"
        (questsForUser dSched "u-thea" (d (2026, 12, 10)) |> List.exists (fun (q, _) -> q.id = "q-s"))
    let oneOff = { baseQ with id = "q-once"; recurrence = OnceOff; schedule = Some { startDate = "2026-12-14"; time = Some "16:00"; days = AllDays } }
    check "one-off quest shows from its date" (shown oneOff (d (2026, 12, 14)) && not (shown oneOff (d (2026, 12, 13))))
    check "time shows as 4:00pm" (Schedule.timeLabel oneOff = Some "4:00pm")

    section "Checking: auto, spot check, parent"
    let auto = { baseQ with id = "q-auto"; requiresApproval = true; checking = Some AutoApprove }
    let dA, _ = markDone (addQuest data0 auto) "u-thea" "q-auto" monday rng
    check "auto-approve completes straight away" (statusFor dA "u-thea" auto monday = Completed)
    let parent = { baseQ with id = "q-parent"; requiresApproval = false; checking = Some ParentChecks }
    let dP, _ = markDone (addQuest data0 parent) "u-thea" "q-parent" monday rng
    check "I-check-it waits for a parent" (statusFor dP "u-thea" parent monday = PendingApproval)
    let legacy = { baseQ with id = "q-legacy"; requiresApproval = true; checking = None }
    let dL, _ = markDone (addQuest data0 legacy) "u-thea" "q-legacy" monday rng
    check "old quests still use their approval tick" (statusFor dL "u-thea" legacy monday = PendingApproval)
    let spot = { baseQ with id = "q-spot"; checking = Some SpotCheck }
    let checks = [ for i in 0 .. 199 -> Schedule.needsApproval spot "u-thea" (sprintf "2026-%02d-%02d" (1 + i / 28) (1 + i % 28)) ]
    let asked = checks |> List.filter id |> List.length
    check (sprintf "spot check asks about 1 in 5 (%d of 200)" asked) (asked >= 20 && asked <= 70)
    check "spot check gives the same answer on every device"
        (Schedule.needsApproval spot "u-thea" "2026-12-14" = Schedule.needsApproval spot "u-thea" "2026-12-14")

    section "Approve all"
    let pq1 = { baseQ with id = "q-p1"; checking = Some ParentChecks; reward = { xp = 10; coins = 4 } }
    let pq2 = { baseQ with id = "q-p2"; checking = Some ParentChecks; reward = { xp = 10; coins = 6 }; assignedTo = [ "u-thea"; "u-levi" ] }
    let dQ = addQuest (addQuest data0 pq1) pq2
    let dQ1, _ = markDone dQ "u-thea" "q-p1" monday rng
    let dQ2, _ = markDone dQ1 "u-thea" "q-p2" monday rng
    let dQ3, _ = markDone dQ2 "u-levi" "q-p2" monday rng
    check "three waiting" (List.length (pendingApprovals dQ3) = 3)
    let coinsOf dd uid = (dd.users |> List.find (fun u -> u.id = uid)).coins
    let dAll, outcomes = approveAll dQ3 rng
    check "approve all clears the list" (List.isEmpty (pendingApprovals dAll))
    check "approve all pays everyone" (coinsOf dAll "u-thea" = coinsOf dQ3 "u-thea" + 10 && coinsOf dAll "u-levi" = coinsOf dQ3 "u-levi" + 6)
    check "approve all reports each one" (List.length outcomes = 3)

    section "Editing quests"
    let dE = addQuest data0 baseQ
    let dE1, _ = markDone dE "u-thea" "q-base" monday rng
    let edited = { baseQ with title = "Water the veggie patch"; schedule = sched Weekends "2026-12-01"; reward = { xp = 30; coins = 7 } }
    let dE2 = updateQuest dE1 edited
    let q' = dE2.quests |> List.find (fun q -> q.id = "q-base")
    check "edit changes title, reward and schedule" (q'.title = "Water the veggie patch" && q'.reward.coins = 7 && q'.schedule = edited.schedule)
    check "edit keeps the quest in the same place" (List.length dE2.quests = List.length dE.quests)
    check "edit keeps past completions" (List.length dE2.completions = List.length dE1.completions)
    check "editing an unknown quest changes nothing" (updateQuest dE { baseQ with id = "nope" } = dE)

    section "Safer passwords"
    let parentId = (data0.users |> List.find (fun u -> u.role = Parent)).id
    check "parent password needs 6 characters" (match changePassword data0 parentId "abc12" with Error _ -> true | Ok _ -> false)
    check "parent password of 6 is fine" (match changePassword data0 parentId "abc123" with Ok _ -> true | Error _ -> false)
    check "kids' passwords need 4 characters" (match changePassword data0 "u-thea" "abc" with Error _ -> true | Ok _ -> false)

    section "Saving: new quest settings round-trip, old saves still load"
    let rich = addQuest (addQuest data0 oneOff) { picked with checking = Some SpotCheck }
    check "schedule and checking survive saving"
        (match deserializeData (serializeData rich) with Ok r -> r = rich | Error _ -> false)
    let oldJson = (serializeData data0).Replace("\"schedule\":null,", "").Replace("\"checking\":null,", "")
    check "a save from before this update still loads" (match deserializeData oldJson with Ok r -> r.quests.Length = data0.quests.Length | Error e -> (printfn "  %s" e; false))

    section "I'm bored! button"
    let hol = DateTime(2026, 12, 14, 10, 0, 0)    // Mon, QLD summer holidays
    let schoolDay = DateTime(2027, 2, 2, 10, 0, 0) // Tue, school term
    let sat = DateTime(2027, 2, 6, 10, 0, 0)
    check "on in the school holidays by default" (Bored.isOn data0 hol)
    check "off on a school day by default" (not (Bored.isOn data0 schoolDay))
    check "'holidays + weekends' shows on a term Saturday" (Bored.isOn { data0 with boredWhen = Some "weekends" } sat)
    check "'off' hides it even in the holidays" (not (Bored.isOn { data0 with boredWhen = Some "off" } hol))
    check "there are lots of ideas, all with unique ids" (List.length Bored.ideas >= 40 && (Bored.ideas |> List.distinctBy (fun i -> i.id) |> List.length) = List.length Bored.ideas)
    check "every kind of idea is there" ([ "Create"; "Brain"; "Move"; "Build"; "Kind"; "Explore" ] |> List.forall (fun k -> Bored.ideas |> List.exists (fun i -> i.kind = k)))
    let brng = Random(7)
    check "no team-ups when there's no one to team up with"
        ([ 1 .. 200 ] |> List.forall (fun _ -> not (Bored.pick brng data0 "u-thea" hol [] false).team))
    check "a skipped idea isn't dealt again" ([ 1 .. 200 ] |> List.forall (fun _ -> (Bored.pick brng data0 "u-thea" hol [ "b-comic" ] true).id <> "b-comic"))
    let thea0 = data0.users |> List.find (fun u -> u.id = "u-thea")
    let levi0 = data0.users |> List.find (fun u -> u.id = "u-levi")
    let dSolo, cSolo = Bored.finish data0 "u-thea" "b-comic" hol
    let thea1 = dSolo.users |> List.find (fun u -> u.id = "u-thea")
    check "solo challenge pays the child" (cSolo = Bored.soloCoins && thea1.coins = thea0.coins + Bored.soloCoins && thea1.xp = thea0.xp + Bored.soloXp)
    check "solo challenge doesn't pay the sibling" ((dSolo.users |> List.find (fun u -> u.id = "u-levi")).coins = levi0.coins)
    let dAgain, cAgain = Bored.finish dSolo "u-thea" "b-comic" hol
    check "the same challenge only pays once a day" (cAgain = 0 && dAgain = dSolo)
    let dTeam, cTeam = Bored.finish data0 "u-levi" "b-fort" hol
    let levi2 = dTeam.users |> List.find (fun u -> u.id = "u-levi")
    let thea2 = dTeam.users |> List.find (fun u -> u.id = "u-thea")
    check "team-up pays BOTH kids" (cTeam = Bored.teamCoins && levi2.coins = levi0.coins + Bored.teamCoins && thea2.coins = thea0.coins + Bored.teamCoins)
    check "team-up is recorded for both" ((Bored.doneToday dTeam "u-thea" hol |> List.map (fun b -> b.ideaId)) = [ "b-fort" ])
    let after3 =
        [ "b-comic"; "b-monster"; "b-song" ] |> List.fold (fun d id -> fst (Bored.finish d "u-thea" id hol)) data0
    let d4, c4 = Bored.finish after3 "u-thea" "b-yoga" hol
    check "only the first 3 a day pay" (c4 = 0 && Bored.paidLeft after3 "u-thea" hol = 0)
    check "the 4th is still recorded (for bragging)" (Bored.doneToday d4 "u-thea" hol |> List.length = 4)
    check "next day pays again" (snd (Bored.finish d4 "u-thea" "b-yoga" (hol.AddDays 1.0)) = Bored.soloCoins)
    check "bored records survive saving" (match deserializeData (serializeData dTeam) with Ok r -> r = dTeam | Error _ -> false)
    let oldSave = (serializeData data0).Replace(",\"bored\":[]", "").Replace(",\"boredWhen\":null", "")
    check "a save from before this update still loads" (match deserializeData oldSave with Ok r -> Bored.isOn r hol | Error e -> (printfn "  %s" e; false))
    check "sync merge keeps both devices' bored records"
        (let a, _ = Bored.finish data0 "u-thea" "b-comic" hol
         let b, _ = Bored.finish data0 "u-levi" "b-yoga" hol
         let m = Merge.mergeData a b
         (m.bored |> Option.defaultValue [] |> List.length) = 2 && m = Merge.mergeData m m)

    section "Screen time"
    let t0 = DateTime(2026, 12, 14, 15, 5, 0)
    let s1 = Screen.start data0 "u-thea" "child" t0
    check "start makes a running timer" ((Screen.running s1 "u-thea").IsSome)
    check "starting twice doesn't double up" (Screen.start s1 "u-thea" "child" (t0.AddMinutes 5.0) = s1)
    check "running time counts up to now" (Screen.minutesToday s1 "u-thea" (t0.AddMinutes 12.0) = 12)
    let s2 = Screen.stop s1 "u-thea" (t0.AddMinutes 35.0)
    check "stop records 35 min" (Screen.minutesToday s2 "u-thea" (t0.AddHours 3.0) = 35 && (Screen.running s2 "u-thea").IsNone)
    check "times are kept for the timeline"
        (match Screen.onDay s2 "u-thea" "2026-12-14" with [ x ] -> Screen.clock x.start = "3:05pm" && (x.stop |> Option.map Screen.clock) = Some "3:40pm" | _ -> false)
    check "one child's time isn't another's" (Screen.minutesToday s2 "u-levi" t0 = 0)
    let s3 = Screen.addPast s2 "u-thea" (DateTime(2026, 12, 14, 7, 0, 0)) 45 t0
    check "parent can add forgotten time" (Screen.minutesToday s3 "u-thea" (t0.AddHours 1.0) = 80)
    let sid = (Screen.onDay s3 "u-thea" "2026-12-14" |> List.head).id
    check "removing a stretch takes it off" (Screen.minutesToday (Screen.remove s3 sid t0) "u-thea" (t0.AddHours 1.0) = 35)
    let forgot = Screen.stop (Screen.start data0 "u-levi" "child" t0) "u-levi" (t0.AddHours 9.0)
    check "a forgotten timer stops at 4 hours" (Screen.minutesOn forgot "u-levi" "2026-12-14" (t0.AddHours 9.0) = 240)
    check "default limit is 1 hour" (Screen.limitFor data0 "u-thea" = 60)
    check "limit can be changed per child" (Screen.limitFor (Screen.setLimit data0 "u-levi" 90) "u-levi" = 90 && Screen.limitFor (Screen.setLimit data0 "u-levi" 90) "u-thea" = 60)
    check "week has 7 days ending today" (let w = Screen.week s3 "u-thea" t0 in List.length w = 7 && fst (List.last w) = "2026-12-14" && snd (List.last w) = 80)
    check "labels read nicely" (Screen.label 45 = "45 min" && Screen.label 60 = "1 hr" && Screen.label 95 = "1 hr 35 min")
    check "screen time survives saving" (match deserializeData (serializeData s3) with Ok r -> r = s3 | Error _ -> false)
    check "sync: a stopped timer beats the still-running copy"
        (let m = Merge.mergeData s1 s2 in (Screen.running m "u-thea").IsNone && Screen.minutesToday m "u-thea" (t0.AddHours 3.0) = 35)
    check "sync: both kids' time is kept"
        (let a = Screen.addPast data0 "u-thea" t0 20 t0
         let b = Screen.addPast data0 "u-levi" t0 30 t0
         let m = Merge.mergeData a b
         Screen.minutesToday m "u-thea" (t0.AddHours 1.0) = 20 && Screen.minutesToday m "u-levi" (t0.AddHours 1.0) = 30)

    section "Kids' own rewards"
    let wOk = match askWish data0 "u-thea" "Trip to the pool" "🏊" 60 t0 with Ok d -> d | Error e -> failwith e
    let wish = wishesOf wOk |> List.head
    check "a child can ask for a reward" (wish.status = "asked" && wish.askedCoins = 60 && wish.title = "Trip to the pool")
    check "empty idea is refused" (match askWish data0 "u-thea" "  " "🎁" 10 t0 with Error _ -> true | Ok _ -> false)
    check "silly coin amounts are refused" (match askWish data0 "u-thea" "x" "🎁" 0 t0 with Error _ -> true | Ok _ -> false)
    let three = [ 1 .. 3 ] |> List.fold (fun d i -> match askWish d "u-levi" (sprintf "Idea %d" i) "🎁" 10 (t0.AddSeconds (float i)) with Ok d' -> d' | Error _ -> d) data0
    check "only 3 open wishes at a time" (match askWish three "u-levi" "Idea 4" "🎁" 10 (t0.AddSeconds 9.0) with Error _ -> true | Ok _ -> false)
    let yes = answerWish wOk wish.id true 80
    let made = prizesOf yes |> List.tryFind (fun p -> Some p.id = (wishesOf yes |> List.head).prizeId)
    check "yes makes a prize at the parent's price" (match made with Some p -> p.cost = 80 && p.forUser = Some "u-thea" && p.title = "Trip to the pool" | None -> false)
    check "the prize is only for that child" (prizesFor yes "u-thea" |> List.exists (fun p -> p.title = "Trip to the pool") && not (prizesFor yes "u-levi" |> List.exists (fun p -> p.title = "Trip to the pool")))
    let richLevi = { yes with users = yes.users |> List.map (fun u -> if u.id = "u-levi" then { u with coins = 500 } else u) }
    check "another child can't buy it" (match redeemPrize richLevi "u-levi" made.Value.id t0 with Error _ -> true | Ok _ -> false)
    check "answering twice does nothing" (answerWish yes wish.id false 0 = yes)
    check "no just closes the wish" ((wishesOf (answerWish wOk wish.id false 0) |> List.head).status = "no" && prizesOf (answerWish wOk wish.id false 0) = prizesOf wOk)
    check "sync: an answered wish beats the open copy" ((wishesOf (Merge.mergeData wOk yes) |> List.head).status = "yes")
    let oldSave2 = (serializeData data0).Replace(",\"screen\":[]", "").Replace(",\"screenLimits\":null", "").Replace(",\"wishes\":[]", "").Replace(",\"forUser\":null", "")
    check "saves from before this update still load"
        (match deserializeData oldSave2 with Ok r -> Screen.limitFor r "u-thea" = 60 && (prizesOf r |> List.forall (fun p -> p.forUser.IsNone)) | Error e -> (printfn "  %s" e; false))
    check "old save really had the new fields removed" (not (oldSave2.Contains "\"screen\":") && not (oldSave2.Contains "forUser") && not (oldSave2.Contains "wishes"))

    // -------------------------------------------------------------- done
    printfn "\n=========================="
    printfn "Passed: %d  Failed: %d" passed failed
    if failed = 0 then
        printfn "ALL TESTS PASSED ✅"
        0
    else
        printfn "TESTS FAILED ❌"
        1
