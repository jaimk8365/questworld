/// Screen-time tracking: kids (or a parent) start and stop a timer; each
/// stretch is kept with its times so the day can be drawn as a timeline.
/// Pure — unit tested on .NET.
module QuestWorld.Screen

open System
open QuestWorld.Domain

let defaultLimit = 60
let stamp (d: DateTime) = d.ToString("yyyy-MM-dd HH:mm")
/// Reads "yyyy-MM-dd HH:mm" by hand (works the same in the browser and .NET).
let parse (s: string) =
    try
        if isNull s || s.Length < 16 then None
        else
            let n (a: int) (l: int) = int (s.Substring(a, l))
            Some (DateTime(n 0 4, n 5 2, n 8 2, n 11 2, n 14 2, 0))
    with _ -> None
let dayOf (s: string) = if s.Length >= 10 then s.Substring(0, 10) else s
let private dayKey (d: DateTime) = d.ToString("yyyy-MM-dd")
/// Longest a forgotten timer can count for.
let maxSessionMins = 240

let sessions (data: AppData) = data.screen |> Option.defaultValue [] |> List.filter (fun s -> not s.deleted)

let limitFor (data: AppData) (userId: string) =
    data.screenLimits |> Option.defaultValue []
    |> List.tryFind (fun l -> l.userId = userId)
    |> Option.map (fun l -> l.minutes) |> Option.defaultValue defaultLimit

let setLimit (data: AppData) (userId: string) (minutes: int) =
    let m = max 0 (min 600 minutes)
    let others = data.screenLimits |> Option.defaultValue [] |> List.filter (fun l -> l.userId <> userId)
    { data with screenLimits = Some (others @ [ { userId = userId; minutes = m } ]) }

let running (data: AppData) (userId: string) =
    sessions data |> List.tryFind (fun s -> s.userId = userId && s.stop.IsNone)

/// Minutes in a session, up to `now` if it's still running (capped).
let minutesOf (now: DateTime) (s: ScreenSession) =
    match parse s.start with
    | None -> 0
    | Some a ->
        let b = s.stop |> Option.bind parse |> Option.defaultValue now
        max 0 (min maxSessionMins (int (Math.Round((b - a).TotalMinutes))))

let onDay (data: AppData) (userId: string) (day: string) =
    sessions data
    |> List.filter (fun s -> s.userId = userId && dayOf s.start = day)
    |> List.sortBy (fun s -> s.start)

let minutesOn (data: AppData) (userId: string) (day: string) (now: DateTime) =
    onDay data userId day |> List.sumBy (minutesOf now)

let minutesToday data userId (now: DateTime) = minutesOn data userId (dayKey now) now

/// Last 7 days, oldest first: (yyyy-MM-dd, minutes).
let week (data: AppData) (userId: string) (now: DateTime) =
    [ for i in 6 .. -1 .. 0 do
        let d = dayKey (now.AddDays(float -i))
        yield d, minutesOn data userId d now ]

let private upsert (data: AppData) (s: ScreenSession) =
    let all = data.screen |> Option.defaultValue []
    if all |> List.exists (fun x -> x.id = s.id) then
        { data with screen = Some (all |> List.map (fun x -> if x.id = s.id then s else x)) }
    else { data with screen = Some (all @ [ s ]) }

/// Start the timer. Does nothing if one is already running.
let start (data: AppData) (userId: string) (by: string) (now: DateTime) =
    match running data userId with
    | Some _ -> data
    | None ->
        upsert data { id = sprintf "s-%s-%s" userId (now.ToString("yyyyMMddHHmmss")); userId = userId
                      start = stamp now; stop = None; addedBy = by; deleted = false; updatedAt = now.ToString("yyyy-MM-dd HH:mm:ss") }

/// Stop the timer. A forgotten timer stops at the 4-hour cap.
let stop (data: AppData) (userId: string) (now: DateTime) =
    match running data userId with
    | None -> data
    | Some s ->
        let a = parse s.start |> Option.defaultValue now
        let endAt = if (now - a).TotalMinutes > float maxSessionMins then a.AddMinutes(float maxSessionMins) else now
        upsert data { s with stop = Some (stamp endAt); updatedAt = now.ToString("yyyy-MM-dd HH:mm:ss") }

/// A parent adds screen time after the fact ("They watched TV 4:00–4:45").
let addPast (data: AppData) (userId: string) (startAt: DateTime) (minutes: int) (now: DateTime) =
    let m = max 1 (min maxSessionMins minutes)
    upsert data { id = sprintf "s-%s-%s-p" userId (startAt.ToString("yyyyMMddHHmmss")); userId = userId
                  start = stamp startAt; stop = Some (stamp (startAt.AddMinutes(float m))); addedBy = "parent"
                  deleted = false; updatedAt = now.ToString("yyyy-MM-dd HH:mm:ss") }

let remove (data: AppData) (sessionId: string) (now: DateTime) =
    match data.screen |> Option.defaultValue [] |> List.tryFind (fun s -> s.id = sessionId) with
    | None -> data
    | Some s -> upsert data { s with deleted = true; updatedAt = now.ToString("yyyy-MM-dd HH:mm:ss") }

/// "1 hr 5 min", "45 min"
let label (mins: int) =
    if mins >= 60 then (if mins % 60 = 0 then sprintf "%d hr" (mins / 60) else sprintf "%d hr %d min" (mins / 60) (mins % 60))
    else sprintf "%d min" mins

/// "3:05pm"
let clock (s: string) =
    match parse s with
    | Some d ->
        let h = d.Hour % 12
        sprintf "%d:%02d%s" (if h = 0 then 12 else h) d.Minute (if d.Hour < 12 then "am" else "pm")
    | None -> s
