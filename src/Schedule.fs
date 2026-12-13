/// Calendar-style quest scheduling: which days a quest shows, Queensland
/// state school holidays, "by" times and spot-check approvals. Pure, unit tested.
module QuestWorld.Schedule

open System
open QuestWorld.Domain

/// Queensland state school holidays (education.qld.gov.au, checked Dec 2026).
/// Inclusive yyyy-MM-dd ranges. Add the next year's dates each December.
let schoolHolidays : (string * string) list =
    [ "2025-12-13", "2026-01-26"
      "2026-04-03", "2026-04-19"
      "2026-06-27", "2026-07-12"
      "2026-09-19", "2026-10-05"
      "2026-12-12", "2027-01-26"
      "2027-03-26", "2027-04-11"
      "2027-06-26", "2027-07-11"
      "2027-09-18", "2027-10-04"
      "2027-12-11", "2028-01-23"
      "2028-04-01", "2028-04-17"
      "2028-06-24", "2028-07-09"
      "2028-09-16", "2028-10-02" ]

let private key (date: DateTime) = date.ToString("yyyy-MM-dd")

let isSchoolHoliday (date: DateTime) =
    let k = key date
    schoolHolidays |> List.exists (fun (a, b) -> k >= a && k <= b)

/// 0 = Monday … 6 = Sunday
let weekdayIndex (date: DateTime) = (int date.DayOfWeek + 6) % 7

let private isWeekend (date: DateTime) = weekdayIndex date >= 5

let dayMatches (rule: DayRule) (date: DateTime) =
    match rule with
    | AllDays -> true
    | SchoolDays -> not (isWeekend date) && not (isSchoolHoliday date)
    | Weekends -> isWeekend date
    | SchoolHolidays -> isSchoolHoliday date
    | PickDays days -> days |> List.contains (weekdayIndex date)

/// Should this quest appear on this date? Quests saved before scheduling always show.
let isScheduledOn (quest: Quest) (date: DateTime) =
    match quest.schedule with
    | None -> true
    | Some s -> key date >= s.startDate && dayMatches s.days date

/// "8:00am" style label for a quest's "by" time.
let timeLabel (quest: Quest) : string option =
    quest.schedule
    |> Option.bind (fun s -> s.time)
    |> Option.bind (fun t ->
        match t.Split(':') with
        | [| h; m |] ->
            match Int32.TryParse h, Int32.TryParse m with
            | (true, hh), (true, mm) when hh >= 0 && hh < 24 && mm >= 0 && mm < 60 ->
                let h12 = if hh % 12 = 0 then 12 else hh % 12
                Some (sprintf "%d:%02d%s" h12 mm (if hh < 12 then "am" else "pm"))
            | _ -> None
        | _ -> None)

let checkingOf (quest: Quest) =
    match quest.checking with
    | Some c -> c
    | None -> if quest.requiresApproval then ParentChecks else AutoApprove

/// Small stable hash, identical in the browser and in .NET (stays well under
/// 2^53, so no overflow differences), for spot checks.
let private stableHash (s: string) =
    let mutable h = 7
    for ch in s do
        h <- (h * 31 + int ch) % 1000003
    h

/// Does this completion need a parent? Spot checks ask about 1 in 5, decided
/// the same way on every device so sync never disagrees.
let needsApproval (quest: Quest) (userId: string) (periodKey: string) =
    match checkingOf quest with
    | ParentChecks -> true
    | AutoApprove -> false
    | SpotCheck -> stableHash (quest.id + "|" + userId + "|" + periodKey) % 5 = 0
