/// Elmish MVU state: model, messages, init and update.
module QuestWorld.State

open System
open Elmish
open QuestWorld.Domain
open QuestWorld.Progression
open QuestWorld.QuestEngine
open QuestWorld.Catalog

// ------------------------------------------------------------------- model

type ChildTab =
    | QuestsTab
    | MapTab
    | ShopTab
    | ArcadeTab
    | BadgesTab
    | ScreenTab

type AdminTab =
    | OverviewTab
    | ApprovalsTab
    | BuilderTab
    | PrizesTab
    | ScreensTab
    | SettingsTab

type QuestForm =
    { title: string
      description: string
      icon: string
      questType: QuestType
      xp: int
      coins: int
      assignThea: bool
      assignLevi: bool
      recurrence: Recurrence
      requiresApproval: bool
      // calendar-style scheduling
      editingId: string option
      startDate: string // yyyy-MM-dd, "" = today
      hasTime: bool
      time: string // "HH:mm"
      repeat: bool
      often: string // daily | school | weekends | holidays | weekly | pick
      pickDays: int list
      checking: Checking }

let emptyForm =
    { title = ""; description = ""; icon = "⭐"
      questType = Chore; xp = 20; coins = 8
      assignThea = true; assignLevi = true
      recurrence = EveryDay; requiresApproval = true
      editingId = None; startDate = ""; hasTime = false; time = "08:00"
      repeat = true; often = "daily"; pickDays = [ 0; 1; 2; 3; 4 ]
      checking = ParentChecks }

/// Fill the form from an existing quest, for editing.
let formOfQuest (q: Quest) : QuestForm =
    let s = q.schedule
    let often, picks =
        match q.recurrence, s |> Option.map (fun x -> x.days) with
        | EveryWeek, _ -> "weekly", emptyForm.pickDays
        | _, Some SchoolDays -> "school", emptyForm.pickDays
        | _, Some Weekends -> "weekends", emptyForm.pickDays
        | _, Some SchoolHolidays -> "holidays", emptyForm.pickDays
        | _, Some (PickDays ds) -> "pick", ds
        | _ -> "daily", emptyForm.pickDays
    { title = q.title; description = q.description; icon = q.icon; questType = q.questType
      xp = q.reward.xp; coins = q.reward.coins
      assignThea = List.contains "u-thea" q.assignedTo; assignLevi = List.contains "u-levi" q.assignedTo
      recurrence = q.recurrence; requiresApproval = q.requiresApproval
      editingId = Some q.id
      startDate = s |> Option.map (fun x -> x.startDate) |> Option.defaultValue ""
      hasTime = s |> Option.bind (fun x -> x.time) |> Option.isSome
      time = s |> Option.bind (fun x -> x.time) |> Option.defaultValue "08:00"
      repeat = q.recurrence <> OnceOff; often = often; pickDays = picks
      checking = Schedule.checkingOf q }

/// Turn the form's repeat choices into a recurrence and a schedule.
let scheduleOfForm (f: QuestForm) (today: DateTime) : Recurrence * QuestSchedule =
    let start = if f.startDate.Trim() = "" then today.ToString("yyyy-MM-dd") else f.startDate.Trim()
    let time = if f.hasTime && f.time.Trim() <> "" then Some (f.time.Trim()) else None
    let recurrence, days =
        if not f.repeat then OnceOff, AllDays
        else
            match f.often with
            | "school" -> EveryDay, SchoolDays
            | "weekends" -> EveryDay, Weekends
            | "holidays" -> EveryDay, SchoolHolidays
            | "weekly" -> EveryWeek, AllDays
            | "pick" -> EveryDay, PickDays (f.pickDays |> List.distinct |> List.sort)
            | _ -> EveryDay, AllDays
    recurrence, { startDate = start; time = time; days = days }

type PrizeForm =
    { title: string
      icon: string
      cost: int }

let emptyPrizeForm = { title = ""; icon = "🎁"; cost = 40 }

type WishForm = { title: string; icon: string; coins: int }
let emptyWish = { title = ""; icon = "🎁"; coins = 30 }

/// Parent adds screen time after the fact.
type PastForm = { kid: string; startTime: string; minutes: int }
let emptyPast = { kid = "u-thea"; startTime = "15:00"; minutes = 30 }

type Celebration =
    { outcome: CompletionOutcome
      forUser: string }

type Model =
    { data: AppData
      currentUserId: string option
      // login screen
      selectedProfile: string option
      passwordInput: string
      staySignedIn: bool
      loginError: string option
      // navigation
      childTab: ChildTab
      adminTab: AdminTab
      // parent quest builder
      questForm: QuestForm
      builderMessage: string option
      // parent password manager
      pwTargetUser: string
      pwNewValue: string
      pwMessage: string option
      // feedback
      celebration: Celebration option
      shopMessage: string option
      // arcade (transient — never persisted)
      arcadeGame: Arcade.Game option
      memoryGame: Memory.Game option
      arcadeResult: ArcadeRunResult option
      arcadeMessage: string option
      // parent prize builder
      prizeForm: PrizeForm
      prizeMessage: string option
      // cross-device sync
      syncToken: string          // "" = sync off
      syncTokenInput: string
      syncStatus: string option
      // push notifications (per-device)
      notifyTarget: string       // profile this device should get alerts for
      notifyStatus: string option
      notifySubscribed: string option
      // "I'm bored!" card on screen (transient)
      boredCard: string option
      boredSkips: string list
      boredMessage: string option
      // screen time + wishes (transient UI state)
      nowTick: int
      pastForm: PastForm
      screenMessage: string option
      wishForm: WishForm
      wishMessage: string option
      wishCosts: Map<string, int> }

let currentUser (model: Model) : User option =
    model.currentUserId
    |> Option.bind (fun id -> model.data.users |> List.tryFind (fun u -> u.id = id))

// ---------------------------------------------------------------- messages

type Msg =
    | SelectProfile of string
    | BackToProfiles
    | PasswordChanged of string
    | AttemptLogin
    | Logout
    | ChildTabChanged of ChildTab
    | AdminTabChanged of AdminTab
    | CompleteQuest of string
    | BoredOpen
    | BoredSpin
    | BoredFinish
    | BoredClose
    | SetBoredWhen of string
    | ScreenStart
    | ScreenStop
    | ScreenTick
    | ScreenStartFor of string
    | ScreenStopFor of string
    | ScreenRemove of string
    | ScreenLimitChanged of string * int
    | PastChanged of PastForm
    | ScreenAddPast
    | WishChanged of WishForm
    | AskWish
    | WishCostChanged of string * int
    | AnswerWish of string * bool
    | DismissCelebration
    | ApproveCompletion of QuestCompletion
    | ApproveAll
    | EditQuest of string
    | CancelEdit
    | RejectCompletion of QuestCompletion
    | BuyCosmetic of string
    | ToggleEquip of string
    | FormChanged of QuestForm
    | SubmitQuest
    | ToggleQuestActive of string * bool
    | DeleteQuest of string
    | ToggleSound
    | PwTargetChanged of string
    | PwValueChanged of string
    | SubmitPassword
    | ResetAllData
    | BuyArcadeToken
    | ArcadeStart
    | ArcadeFlap
    | ArcadeTick
    | ArcadeExit
    | MemoryStart
    | MemoryFlip of int
    | MemoryResolve
    | MemoryExit
    | RedeemPrize of string
    | PrizeFormChanged of PrizeForm
    | SubmitPrize
    | TogglePrizeActive of string * bool
    | DeletePrize of string
    | FulfillRedemption of string
    | RefundRedemption of string
    | SyncTokenInputChanged of string
    | SaveSyncToken
    | DisableSync
    | SyncNow
    | SyncDone of AppData
    | SyncFailed of exn
    | StaySignedInToggled of bool
    | NotifyTargetChanged of string
    | EnableNotifications
    | NotifyResult of Result<string, string>

// -------------------------------------------------------------------- init

let private syncCmd (token: string) (data: AppData) : Cmd<Msg> =
    Cmd.OfPromise.either (Sync.syncOnce token) data SyncDone SyncFailed

let init () : Model * Cmd<Msg> =
    let data =
        match Storage.loadData () with
        | Some d -> d
        | None ->
            let seed = seedData
            Storage.saveData seed
            seed
    let session = Storage.loadSession ()
    let userId =
        session
        |> Option.map (fun s -> s.userId)
        |> Option.filter (fun id -> data.users |> List.exists (fun u -> u.id = id))
    let syncToken = Sync.loadToken ()
    { data = data
      currentUserId = userId
      selectedProfile = None
      passwordInput = ""
      staySignedIn = true
      loginError = None
      childTab = QuestsTab
      adminTab = OverviewTab
      questForm = emptyForm
      builderMessage = None
      pwTargetUser = "u-thea"
      pwNewValue = ""
      pwMessage = None
      celebration = None
      shopMessage = None
      arcadeGame = None
      memoryGame = None
      arcadeResult = None
      arcadeMessage = None
      prizeForm = emptyPrizeForm
      prizeMessage = None
      syncToken = syncToken
      syncTokenInput = ""
      syncStatus = (if syncToken = "" then None else Some "Syncing…")
      notifyTarget = "u-thea"
      notifyStatus = None
      notifySubscribed = Notifications.subscribedFor ()
      boredCard = None
      boredSkips = []
      boredMessage = None
      nowTick = 0
      pastForm = emptyPast
      screenMessage = None
      wishForm = emptyWish
      wishMessage = None
      wishCosts = Map.empty },
    (if syncToken = "" then Cmd.none else syncCmd syncToken data)

// ------------------------------------------------------------------ update

let private rng = Random()

let private persist (data: AppData) : Cmd<Msg> =
    Cmd.ofEffect (fun _ -> Storage.saveData data)

let private playFor (model: Model) (sound: unit -> unit) =
    if model.data.settings.soundOn then sound ()

let private updateCore (msg: Msg) (model: Model) : Model * Cmd<Msg> =
    match msg with
    // ------------------------------------------------------------- login
    | SelectProfile id ->
        playFor model Sounds.tap
        { model with selectedProfile = Some id; passwordInput = ""; loginError = None }, Cmd.none

    | BackToProfiles ->
        { model with selectedProfile = None; passwordInput = ""; loginError = None }, Cmd.none

    | PasswordChanged value ->
        { model with passwordInput = value; loginError = None }, Cmd.none

    | AttemptLogin ->
        match model.selectedProfile |> Option.bind (fun id -> model.data.users |> List.tryFind (fun u -> u.id = id)) with
        | None -> model, Cmd.none
        | Some user ->
            match Auth.login model.data.users user.username model.passwordInput with
            | Error e ->
                playFor model Sounds.oops
                { model with loginError = Some e }, Cmd.none
            | Ok user ->
                playFor model Sounds.questComplete
                let session = { userId = user.id; loggedInAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm") }
                let stay = model.staySignedIn
                { model with
                    currentUserId = Some user.id
                    selectedProfile = None
                    passwordInput = ""
                    loginError = None
                    childTab = QuestsTab
                    adminTab = OverviewTab },
                // unticked "keep me signed in" → session lives in memory only
                Cmd.ofEffect (fun _ -> Storage.saveSession (if stay then Some session else None))

    | Logout ->
        { model with currentUserId = None; selectedProfile = None; celebration = None
                     arcadeGame = None; memoryGame = None; arcadeResult = None
                     boredCard = None; boredSkips = []; boredMessage = None
                     wishMessage = None; screenMessage = None },
        Cmd.ofEffect (fun _ -> Storage.saveSession None)

    // -------------------------------------------------------- navigation
    | ChildTabChanged tab ->
        playFor model Sounds.tap
        { model with childTab = tab; shopMessage = None
                     arcadeGame = None; memoryGame = None; arcadeResult = None; arcadeMessage = None }, Cmd.none

    | AdminTabChanged tab ->
        { model with adminTab = tab; builderMessage = None; pwMessage = None }, Cmd.none

    // ------------------------------------------------------ quest flow
    | CompleteQuest questId ->
        match model.currentUserId with
        | None -> model, Cmd.none
        | Some userId ->
            let data', outcome = markDone model.data userId questId DateTime.Now rng
            match outcome with
            | None -> model, Cmd.none
            | Some o ->
                if o.pendingApproval then playFor model Sounds.tap
                elif o.levelAfter > o.levelBefore then playFor model Sounds.levelUp
                else playFor model Sounds.questComplete
                { model with data = data'; celebration = Some { outcome = o; forUser = userId } },
                persist data'

    | DismissCelebration ->
        { model with celebration = None }, Cmd.none

    | ApproveCompletion completion ->
        let data', _ = approve model.data completion rng
        { model with data = data' }, persist data'

    | ApproveAll ->
        let data', _ = approveAll model.data rng
        { model with data = data' }, persist data'

    | EditQuest questId ->
        match model.data.quests |> List.tryFind (fun q -> q.id = questId) with
        | Some q -> { model with questForm = formOfQuest q; builderMessage = None }, Cmd.none
        | None -> model, Cmd.none

    | CancelEdit ->
        { model with questForm = emptyForm; builderMessage = None }, Cmd.none

    | RejectCompletion completion ->
        let data' = reject model.data completion
        { model with data = data' }, persist data'

    // -------------------------------------------------------------- shop
    | BuyCosmetic cosmeticId ->
        match model.currentUserId with
        | None -> model, Cmd.none
        | Some userId ->
            match buyCosmetic model.data userId cosmeticId with
            | Error e ->
                playFor model Sounds.oops
                { model with shopMessage = Some e }, Cmd.none
            | Ok data' ->
                playFor model Sounds.coin
                { model with data = data'; shopMessage = Some "Unlocked! It's yours! 🎉" }, persist data'

    | ToggleEquip cosmeticId ->
        match model.currentUserId with
        | None -> model, Cmd.none
        | Some userId ->
            playFor model Sounds.tap
            let data' = toggleEquip model.data userId cosmeticId
            { model with data = data' }, persist data'

    // ----------------------------------------------------- quest builder
    | FormChanged form ->
        { model with questForm = form; builderMessage = None }, Cmd.none

    | SubmitQuest ->
        let f = model.questForm
        let assignees =
            [ if f.assignThea then "u-thea"
              if f.assignLevi then "u-levi" ]
        if f.title.Trim() = "" then
            { model with builderMessage = Some "Give the quest a title." }, Cmd.none
        elif List.isEmpty assignees then
            { model with builderMessage = Some "Assign the quest to at least one child." }, Cmd.none
        elif f.repeat && f.often = "pick" && List.isEmpty f.pickDays then
            { model with builderMessage = Some "Pick at least one day." }, Cmd.none
        else
            let recurrence, schedule = scheduleOfForm f DateTime.Now
            let existing = f.editingId |> Option.bind (fun id -> model.data.quests |> List.tryFind (fun q -> q.id = id))
            let quest =
                { id = (match existing with Some q -> q.id | None -> "q-" + string (DateTime.Now.Ticks))
                  title = f.title.Trim()
                  description = f.description.Trim()
                  icon = (if f.icon.Trim() = "" then "⭐" else f.icon.Trim())
                  questType = f.questType
                  reward = { xp = max 1 f.xp; coins = max 0 f.coins }
                  assignedTo = assignees
                  recurrence = recurrence
                  requiresApproval = (f.checking = ParentChecks)
                  active = (match existing with Some q -> q.active | None -> true)
                  schedule = Some schedule
                  checking = Some f.checking }
            let data', verb =
                match existing with
                | Some _ -> updateQuest model.data quest, "saved"
                | None -> addQuest model.data quest, "created"
            { model with data = data'; questForm = emptyForm; builderMessage = Some (sprintf "Quest “%s” %s! ✅" quest.title verb) },
            persist data'

    | ToggleQuestActive (questId, active) ->
        let data' = setQuestActive model.data questId active
        { model with data = data' }, persist data'

    | DeleteQuest questId ->
        let data' = deleteQuest model.data questId
        { model with data = data' }, persist data'

    // ----------------------------------------------------------- settings
    // ------------------------------------------------------ I'm bored!
    | BoredOpen ->
        match model.currentUserId with
        | None -> model, Cmd.none
        | Some uid ->
            let canTeam = not (List.isEmpty (Bored.teammates model.data uid))
            let i = Bored.pick rng model.data uid DateTime.Now [] canTeam
            { model with boredCard = Some i.id; boredSkips = [ i.id ]; boredMessage = None }, Cmd.none

    | BoredSpin ->
        match model.currentUserId with
        | Some uid when List.length model.boredSkips < 3 ->
            let canTeam = not (List.isEmpty (Bored.teammates model.data uid))
            let i = Bored.pick rng model.data uid DateTime.Now model.boredSkips canTeam
            { model with boredCard = Some i.id; boredSkips = i.id :: model.boredSkips }, Cmd.none
        | _ -> model, Cmd.none

    | BoredFinish ->
        match model.currentUserId, model.boredCard |> Option.bind Bored.tryIdea with
        | Some uid, Some i ->
            let data', coins = Bored.finish model.data uid i.id DateTime.Now
            let msg =
                if coins > 0 && i.team then sprintf "🎉 Team win! +%d coins each. Awesome teamwork!" coins
                elif coins > 0 then sprintf "🎉 Boredom busted! +%d coins" coins
                else "🎉 Boredom busted! (Coins are done for today, but that was still awesome.)"
            { model with data = data'; boredCard = None; boredSkips = []; boredMessage = Some msg }, Cmd.none
        | _ -> model, Cmd.none

    | BoredClose ->
        { model with boredCard = None; boredSkips = []; boredMessage = None }, Cmd.none

    | SetBoredWhen w ->
        { model with data = { model.data with boredWhen = (if w = "holidays" then None else Some w) } }, Cmd.none

    // ------------------------------------------------------ screen time
    | ScreenStart ->
        match model.currentUserId with
        | Some uid -> { model with data = Screen.start model.data uid "child" DateTime.Now }, Cmd.none
        | None -> model, Cmd.none
    | ScreenStop ->
        match model.currentUserId with
        | Some uid -> { model with data = Screen.stop model.data uid DateTime.Now }, Cmd.none
        | None -> model, Cmd.none
    | ScreenTick -> { model with nowTick = model.nowTick + 1 }, Cmd.none
    | ScreenStartFor uid -> { model with data = Screen.start model.data uid "parent" DateTime.Now }, Cmd.none
    | ScreenStopFor uid -> { model with data = Screen.stop model.data uid DateTime.Now }, Cmd.none
    | ScreenRemove sid -> { model with data = Screen.remove model.data sid DateTime.Now }, Cmd.none
    | ScreenLimitChanged (uid, m) -> { model with data = Screen.setLimit model.data uid m }, Cmd.none
    | PastChanged f -> { model with pastForm = f; screenMessage = None }, Cmd.none
    | ScreenAddPast ->
        let f = model.pastForm
        let ok, h, m =
            match f.startTime.Split(':') with
            | [| a; b |] ->
                match Int32.TryParse a, Int32.TryParse b with
                | (true, h), (true, m) when h >= 0 && h < 24 && m >= 0 && m < 60 -> true, h, m
                | _ -> false, 0, 0
            | _ -> false, 0, 0
        if not ok then { model with screenMessage = Some "Pick a start time." }, Cmd.none
        elif f.minutes < 1 then { model with screenMessage = Some "Add at least 1 minute." }, Cmd.none
        else
            let now = DateTime.Now
            let startAt = DateTime(now.Year, now.Month, now.Day, h, m, 0)
            { model with data = Screen.addPast model.data f.kid startAt f.minutes now
                         screenMessage = Some (sprintf "Added %s ✅" (Screen.label f.minutes)) }, Cmd.none

    // ------------------------------------------------------ wishes
    | WishChanged f -> { model with wishForm = f; wishMessage = None }, Cmd.none
    | AskWish ->
        match model.currentUserId with
        | None -> model, Cmd.none
        | Some uid ->
            let f = model.wishForm
            match askWish model.data uid f.title f.icon f.coins DateTime.Now with
            | Ok d -> { model with data = d; wishForm = emptyWish; wishMessage = Some "💭 Sent to the Quest Master!" }, Cmd.none
            | Error e -> { model with wishMessage = Some e }, Cmd.none
    | WishCostChanged (wid, c) -> { model with wishCosts = model.wishCosts.Add(wid, c) }, Cmd.none
    | AnswerWish (wid, yes) ->
        let asked = wishesOf model.data |> List.tryFind (fun w -> w.id = wid) |> Option.map (fun w -> w.askedCoins) |> Option.defaultValue 30
        let cost = model.wishCosts.TryFind wid |> Option.defaultValue asked
        { model with data = answerWish model.data wid yes cost }, Cmd.none

    | ToggleSound ->
        let data' = { model.data with settings = { model.data.settings with soundOn = not model.data.settings.soundOn } }
        { model with data = data' }, persist data'

    | PwTargetChanged id ->
        { model with pwTargetUser = id; pwMessage = None }, Cmd.none

    | PwValueChanged v ->
        { model with pwNewValue = v; pwMessage = None }, Cmd.none

    | SubmitPassword ->
        match Auth.changePassword model.data model.pwTargetUser model.pwNewValue with
        | Error e -> { model with pwMessage = Some e }, Cmd.none
        | Ok data' ->
            { model with data = data'; pwNewValue = ""; pwMessage = Some "Password updated ✅" },
            persist data'

    | ResetAllData ->
        let seed = seedData
        { model with data = seed; currentUserId = None; selectedProfile = None },
        Cmd.batch [ persist seed; Cmd.ofEffect (fun _ -> Storage.saveSession None) ]

    // ------------------------------------------------------------ arcade
    | BuyArcadeToken ->
        match model.currentUserId with
        | None -> model, Cmd.none
        | Some userId ->
            match buyArcadeToken model.data userId with
            | Error e ->
                playFor model Sounds.oops
                { model with arcadeMessage = Some e }, Cmd.none
            | Ok data' ->
                playFor model Sounds.coin
                { model with data = data'; arcadeMessage = Some "Token bought! 🎟️" }, persist data'

    | ArcadeStart ->
        match model.currentUserId with
        | None -> model, Cmd.none
        | Some userId ->
            match spendArcadeToken model.data userId with
            | None ->
                playFor model Sounds.oops
                { model with arcadeMessage = Some "You need a token — 10 🪙 in the booth!" }, Cmd.none
            | Some data' ->
                playFor model Sounds.tap
                { model with
                    data = data'
                    arcadeGame = Some (Arcade.newGame rng)
                    memoryGame = None
                    arcadeResult = None
                    arcadeMessage = None },
                persist data'

    | ArcadeFlap ->
        { model with arcadeGame = model.arcadeGame |> Option.map Arcade.flap }, Cmd.none

    | ArcadeTick ->
        match model.arcadeGame, model.currentUserId with
        | Some game, Some userId when game.phase = Arcade.Flying ->
            let game' = Arcade.step rng game
            if game'.phase = Arcade.GameOver then
                let data', result = finishArcadeRun model.data userId game'.score game'.stars DateTime.Now
                if result.newBest then playFor model Sounds.levelUp
                elif result.coinsEarned > 0 then playFor model Sounds.coin
                { model with data = data'; arcadeGame = Some game'; arcadeResult = Some result },
                persist data'
            else
                { model with arcadeGame = Some game' }, Cmd.none
        | _ -> model, Cmd.none

    | ArcadeExit ->
        { model with arcadeGame = None; memoryGame = None; arcadeResult = None }, Cmd.none

    // ------------------------------------------------------ memory game
    | MemoryStart ->
        match model.currentUserId, currentUser model with
        | Some userId, Some user ->
            match spendArcadeToken model.data userId with
            | None ->
                playFor model Sounds.oops
                { model with arcadeMessage = Some "You need a token — 10 🪙 in the booth!" }, Cmd.none
            | Some data' ->
                playFor model Sounds.tap
                { model with
                    data = data'
                    memoryGame = Some (Memory.newGame rng (Catalog.memoryFaces user.theme))
                    arcadeGame = None
                    arcadeResult = None
                    arcadeMessage = None },
                persist data'
        | _ -> model, Cmd.none

    | MemoryFlip i ->
        match model.memoryGame, model.currentUserId with
        | Some game, Some userId when game.phase = Memory.Playing ->
            let game' = Memory.flip i game
            if game' = game then model, Cmd.none
            else
                playFor model Sounds.tap
                if game'.phase = Memory.Done then
                    let data', result = finishMemoryRun model.data userId game' DateTime.Now
                    if result.newBest then playFor model Sounds.levelUp else playFor model Sounds.coin
                    { model with data = data'; memoryGame = Some game'; arcadeResult = Some result },
                    persist data'
                elif game'.locked.IsSome then
                    // flip the mismatched pair back after a beat
                    { model with memoryGame = Some game' },
                    Cmd.ofEffect (fun dispatch ->
                        Browser.Dom.window.setTimeout ((fun () -> dispatch MemoryResolve), 900) |> ignore)
                else
                    { model with memoryGame = Some game' }, Cmd.none
        | _ -> model, Cmd.none

    | MemoryResolve ->
        { model with memoryGame = model.memoryGame |> Option.map Memory.resolve }, Cmd.none

    | MemoryExit ->
        { model with memoryGame = None; arcadeResult = None }, Cmd.none

    // ------------------------------------------------------- prize shop
    | RedeemPrize prizeId ->
        match model.currentUserId with
        | None -> model, Cmd.none
        | Some userId ->
            match redeemPrize model.data userId prizeId DateTime.Now with
            | Error e ->
                playFor model Sounds.oops
                { model with shopMessage = Some e }, Cmd.none
            | Ok (data', prize) ->
                playFor model Sounds.questComplete
                { model with
                    data = data'
                    shopMessage = Some (sprintf "🎉 %s is yours! The Quest Master will hand it over." prize.title) },
                persist data'

    | PrizeFormChanged form ->
        { model with prizeForm = form; prizeMessage = None }, Cmd.none

    | SubmitPrize ->
        let f = model.prizeForm
        if f.title.Trim() = "" then
            { model with prizeMessage = Some "Give the prize a name." }, Cmd.none
        elif f.cost < 1 then
            { model with prizeMessage = Some "Cost must be at least 1 coin." }, Cmd.none
        else
            let prize =
                { id = "p-" + string DateTime.Now.Ticks
                  title = f.title.Trim()
                  icon = (if f.icon.Trim() = "" then "🎁" else f.icon.Trim())
                  cost = f.cost
                  active = true
                  forUser = None }
            let data' = addPrize model.data prize
            { model with data = data'; prizeForm = emptyPrizeForm
                         prizeMessage = Some (sprintf "Prize “%s” added! ✅" prize.title) },
            persist data'

    | TogglePrizeActive (prizeId, active) ->
        let data' = setPrizeActive model.data prizeId active
        { model with data = data' }, persist data'

    | DeletePrize prizeId ->
        let data' = deletePrize model.data prizeId
        { model with data = data' }, persist data'

    | FulfillRedemption id ->
        let data' = fulfillRedemption model.data id
        { model with data = data' }, persist data'

    | RefundRedemption id ->
        let data' = refundRedemption model.data id
        { model with data = data' }, persist data'

    // -------------------------------------------------------------- sync
    | SyncTokenInputChanged v ->
        { model with syncTokenInput = v }, Cmd.none

    | SaveSyncToken ->
        let token = model.syncTokenInput.Trim()
        if token = "" then
            { model with syncStatus = Some "Paste the sync key first." }, Cmd.none
        else
            { model with syncToken = token; syncTokenInput = ""; syncStatus = Some "Connecting…" },
            Cmd.batch [ Cmd.ofEffect (fun _ -> Sync.saveToken token); syncCmd token model.data ]

    | DisableSync ->
        { model with syncToken = ""; syncTokenInput = ""; syncStatus = Some "Sync is off — this device is on its own again." },
        Cmd.ofEffect (fun _ -> Sync.saveToken "")

    | SyncNow ->
        if model.syncToken = "" then model, Cmd.none
        else { model with syncStatus = Some "Syncing…" }, syncCmd model.syncToken model.data

    | SyncDone merged ->
        // local actions may have landed while the sync was in flight
        let final = Merge.mergeData merged model.data
        { model with
            data = final
            syncStatus = Some (sprintf "✓ Synced %s" (DateTime.Now.ToString("HH:mm"))) },
        Cmd.ofEffect (fun _ -> Storage.saveData final)

    | SyncFailed e ->
        let msg = if isNull e.Message then "connection problem" else e.Message
        { model with syncStatus = Some (sprintf "⚠️ Sync problem: %s" msg) }, Cmd.none

    | StaySignedInToggled v ->
        { model with staySignedIn = v }, Cmd.none

    // ------------------------------------------------------ notifications
    | NotifyTargetChanged id ->
        { model with notifyTarget = id; notifyStatus = None }, Cmd.none

    | EnableNotifications ->
        if model.syncToken = "" then
            { model with notifyStatus = Some "Turn sync on first — alerts travel through the family sync." }, Cmd.none
        else
            { model with notifyStatus = Some "Asking this device for permission…" },
            Cmd.OfPromise.either (Notifications.enable model.syncToken) model.notifyTarget NotifyResult (fun e -> NotifyResult (Error (string e.Message)))

    | NotifyResult (Ok userId) ->
        let name =
            model.data.users
            |> List.tryFind (fun u -> u.id = userId)
            |> Option.map (fun u -> u.displayName)
            |> Option.defaultValue userId
        { model with
            notifySubscribed = Some userId
            notifyStatus = Some (sprintf "✓ This device now gets %s's alerts 🔔" name) }, Cmd.none

    | NotifyResult (Error e) ->
        { model with notifyStatus = Some (sprintf "⚠️ %s" e) }, Cmd.none

// ---------------------------------------------------- stamping + sync push

let private nowStamp () = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")

/// Marks every changed user/completion with a fresh timestamp and bumps the
/// catalog revision on quest/prize edits — the raw material Merge needs.
let private stampChanges (before: AppData) (after: AppData) : AppData =
    let now = nowStamp ()
    let users =
        after.users
        |> List.map (fun u ->
            match before.users |> List.tryFind (fun o -> o.id = u.id) with
            | Some o when o = u -> u
            | _ -> { u with touchedAt = Some now })
    let completions =
        after.completions
        |> List.map (fun c ->
            match before.completions
                  |> List.tryFind (fun o -> o.questId = c.questId && o.userId = c.userId && o.periodKey = c.periodKey) with
            | Some o when o = c -> c
            | _ -> { c with updatedAt = Some now })
    let catalogChanged =
        after.quests <> before.quests || prizesOf after <> prizesOf before || after.boredWhen <> before.boredWhen || after.screenLimits <> before.screenLimits
    let rev = max (after.catalogRev |> Option.defaultValue 0) (before.catalogRev |> Option.defaultValue 0)
    { after with
        users = users
        completions = completions
        catalogRev = Some (if catalogChanged then rev + 1 else rev) }

/// Wraps updateCore: any action that changed the data gets stamped for
/// merge, saved locally, and pushed to the cloud (when sync is on).
let update (msg: Msg) (model: Model) : Model * Cmd<Msg> =
    match msg with
    | SyncDone _ | SyncFailed _ | SyncNow | SyncTokenInputChanged _ | SaveSyncToken | DisableSync ->
        updateCore msg model
    | _ ->
        let model', cmd = updateCore msg model
        if model'.data = model.data then model', cmd
        else
            let stamped = stampChanges model.data model'.data
            { model' with data = stamped },
            Cmd.batch [
                cmd
                Cmd.ofEffect (fun _ -> Storage.saveData stamped)
                if model'.syncToken <> "" then syncCmd model'.syncToken stamped
            ]

/// Subscriptions: the arcade tick (while flying) and the sync poll (while
/// sync is configured).
let subscribe (model: Model) : Sub<Msg> =
    [
        if Screen.sessions model.data |> List.exists (fun s -> s.stop.IsNone) then
            [ "screen-tick" ],
            fun dispatch ->
                let id = Browser.Dom.window.setInterval ((fun () -> dispatch ScreenTick), 20000)
                { new System.IDisposable with
                    member _.Dispose() = Browser.Dom.window.clearInterval id }
        match model.arcadeGame with
        | Some game when game.phase = Arcade.Flying ->
            [ "arcade-tick" ],
            fun dispatch ->
                let id = Browser.Dom.window.setInterval ((fun () -> dispatch ArcadeTick), 33)
                { new System.IDisposable with
                    member _.Dispose() = Browser.Dom.window.clearInterval id }
        | _ -> ()
        if model.syncToken <> "" then
            [ "sync-poll" ],
            fun dispatch ->
                let id = Browser.Dom.window.setInterval ((fun () -> dispatch SyncNow), 60000)
                { new System.IDisposable with
                    member _.Dispose() = Browser.Dom.window.clearInterval id }
    ]
