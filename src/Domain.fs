/// QuestWorld core data models.
/// Pure F# — shared between the Fable (browser) build and the .NET test build.
module QuestWorld.Domain

type ProfileTheme =
    | DragonDream // Thea — pastel dragons
    | BlockCraft  // Levi — pixel block world
    | AdminClean  // Parent dashboard

type Role =
    | Child
    | Parent

type QuestType =
    | Daily
    | Weekly
    | Behaviour
    | Chore
    | Bonus

type Recurrence =
    | OnceOff
    | EveryDay
    | EveryWeek

type QuestStatus =
    | Available
    | PendingApproval
    | Completed
    // Kept as a record (not deleted) so cross-device sync can't resurrect
    // a rejected claim. Children see Rejected quests as claimable again.
    | Rejected

type Reward =
    { xp: int
      coins: int }

/// Which days a scheduled quest shows (Queensland state school calendar).
type DayRule =
    | AllDays
    | SchoolDays
    | Weekends
    | SchoolHolidays
    | PickDays of int list // 0 = Monday … 6 = Sunday

/// How a finished quest is checked.
type Checking =
    | ParentChecks // coins after a parent approves
    | AutoApprove // coins straight away
    | SpotCheck // coins straight away for most; about 1 in 5 asks a parent

/// Calendar-style schedule: starts on a date, optional "by" time, which days.
type QuestSchedule =
    { startDate: string // yyyy-MM-dd
      time: string option // "HH:mm"
      days: DayRule }

type Quest =
    { id: string
      title: string
      description: string
      icon: string
      questType: QuestType
      reward: Reward
      assignedTo: string list   // user ids
      recurrence: Recurrence
      requiresApproval: bool
      active: bool
      // option so quests saved before scheduling still decode
      schedule: QuestSchedule option
      checking: Checking option }

/// One record per (quest, user, period). Period key is "once",
/// a day key ("2026-07-05") or a week key (Monday's day key).
type QuestCompletion =
    { questId: string
      userId: string
      periodKey: string
      status: QuestStatus
      completedAt: string
      // last-modified stamp for sync merge; option so old saves decode
      updatedAt: string option }

type CosmeticKind =
    | Skin
    | Accessory
    | Trail
    | Background

type Cosmetic =
    { id: string
      name: string
      icon: string
      kind: CosmeticKind
      price: int
      theme: ProfileTheme }

type Inventory =
    { owned: string list      // cosmetic ids
      equipped: string list }

type AvatarStage =
    { minLevel: int
      name: string
      emoji: string
      blurb: string }

type LootResult =
    | CoinDrop of int
    | XpBoost of int
    | CosmeticDrop of string  // cosmetic id

type ArcadeProgress =
    { tokens: int
      bestScore: int
      totalRuns: int }

type User =
    { id: string
      username: string
      displayName: string
      passwordHash: string
      role: Role
      theme: ProfileTheme
      xp: int
      coins: int
      inventory: Inventory
      badges: string list
      // option so v1 saves (which lack the field) still decode — None = never played
      arcade: ArcadeProgress option
      // last-modified stamp for sync merge
      touchedAt: string option }

type LoginSession =
    { userId: string
      loggedInAt: string }

type Settings =
    { soundOn: bool }

/// A real-world reward the parent offers (screen time, outings…).
type Prize =
    { id: string
      title: string
      icon: string
      cost: int
      active: bool
      // a reward a child asked for; only that child sees it (None = everyone)
      forUser: string option }

/// A child has spent coins on a prize; parent marks it given (or refunds).
type Redemption =
    { id: string
      prizeId: string
      userId: string
      redeemedAt: string
      fulfilled: bool
      // refunds mark instead of delete, so sync can't resurrect them
      cancelled: bool option }

/// Best score per (user, game, week) — feeds the family scoreboard.
type ArcadeScore =
    { userId: string
      game: string   // "flight" | "memory"
      score: int
      weekKey: string }

/// An "I'm bored!" challenge a child finished. Team challenges record one per child.
type BoredDone =
    { id: string          // idea|user|day, so the same challenge only pays once a day
      ideaId: string
      userId: string
      day: string         // yyyy-MM-dd
      teamWith: string option
      coins: int
      doneAt: string }

/// One stretch of screen time. stop = None while it's running.
type ScreenSession =
    { id: string
      userId: string
      start: string          // yyyy-MM-dd HH:mm
      stop: string option    // yyyy-MM-dd HH:mm
      addedBy: string        // "child" | "parent"
      deleted: bool
      updatedAt: string }

type ScreenLimit =
    { userId: string
      minutes: int }         // daily allowance

/// A reward a child asks for. The parent says yes (and sets the coins) or no.
type Wish =
    { id: string
      userId: string
      title: string
      icon: string
      askedCoins: int
      status: string         // "asked" | "yes" | "no"
      prizeId: string option
      askedAt: string }

type AppData =
    { schemaVersion: int
      users: User list
      quests: Quest list
      completions: QuestCompletion list
      settings: Settings
      // option so older saves (without these fields) still decode
      arcadeScores: ArcadeScore list option
      prizes: Prize list option
      redemptions: Redemption list option
      // bumped on any quest/prize admin edit; sync takes the catalog
      // (quests + prizes) wholesale from the higher revision
      catalogRev: int option
      // "I'm bored!" button: finished challenges and when the button shows
      bored: BoredDone list option
      boredWhen: string option
      // screen time + kids' own rewards
      screen: ScreenSession list option
      screenLimits: ScreenLimit list option
      wishes: Wish list option } // "holidays" (default) | "weekends" | "always" | "off"

/// Everything the UI needs to celebrate a completion.
type CompletionOutcome =
    { quest: Quest
      reward: Reward
      loot: LootResult option
      levelBefore: int
      levelAfter: int
      newBadges: string list
      pendingApproval: bool }
