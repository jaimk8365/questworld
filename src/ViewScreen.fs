/// Screen-time visuals shared by the kids' and the Quest Master's screens:
/// a ring (used vs allowed), a day timeline with real times, and a week chart.
module QuestWorld.ViewScreen

open System
open Feliz
open QuestWorld.Domain
open QuestWorld.State

let private colourFor used limit =
    if limit > 0 && used > limit then "#e53935"
    elif limit > 0 && float used >= 0.75 * float limit then "#fb8c00"
    else "#43a047"

/// Big ring: minutes used today against the daily allowance.
let ring (used: int) (limit: int) (size: int) =
    let pct = if limit <= 0 then 100.0 else min 100.0 (float used / float limit * 100.0)
    let c = colourFor used limit
    Html.div [
        prop.className "st-ring"
        prop.style [ style.width size; style.height size
                     style.custom ("background", sprintf "conic-gradient(%s %.1f%%, #e9e6ef 0)" c pct) ]
        prop.children [
            Html.div [
                prop.className "st-ring-hole"
                prop.children [
                    Html.div [ prop.className "st-ring-big"; prop.text (Screen.label used) ]
                    Html.div [ prop.className "st-ring-small"; prop.text (if limit > 0 then "of " + Screen.label limit else "no limit") ]
                ]
            ]
        ]
    ]

let leftText used limit =
    if limit <= 0 then ""
    elif used > limit then sprintf "⚠️ %s over today" (Screen.label (used - limit))
    elif used = limit then "That's all for today 🛑"
    else sprintf "%s left today" (Screen.label (limit - used))

/// 6am–10pm strip with a block for each stretch of screen time.
let timeline (sessions: ScreenSession list) (now: DateTime) =
    let dayStart, dayEnd = 6.0 * 60.0, 22.0 * 60.0
    let pos (d: DateTime) = (float (d.Hour * 60 + d.Minute) - dayStart) / (dayEnd - dayStart) * 100.0 |> max 0.0 |> min 100.0
    Html.div [
        prop.className "st-timeline"
        prop.children [
            Html.div [
                prop.className "st-track"
                prop.children [
                    for s in sessions do
                        match Screen.parse s.start with
                        | Some a ->
                            let b = s.stop |> Option.bind Screen.parse |> Option.defaultValue now
                            let left = pos a
                            let width = max 1.2 (pos b - left)
                            Html.div [
                                prop.className (if s.stop.IsNone then "st-block live" else "st-block")
                                prop.title (sprintf "%s – %s" (Screen.clock s.start) (s.stop |> Option.map Screen.clock |> Option.defaultValue "now"))
                                prop.style [ style.left (length.percent left); style.width (length.percent width) ]
                            ]
                        | None -> Html.none
                    if now.Hour >= 6 && now.Hour < 22 then
                        Html.div [ prop.className "st-now"; prop.style [ style.left (length.percent (pos now)) ] ]
                ]
            ]
            Html.div [
                prop.className "st-hours"
                prop.children [ for h, l in [ 6, "6am"; 9, "9am"; 12, "12pm"; 15, "3pm"; 18, "6pm"; 21, "9pm" ] ->
                                  Html.span [ prop.style [ style.left (length.percent ((float h * 60.0 - dayStart) / (dayEnd - dayStart) * 100.0)) ]; prop.text l ] ]
            ]
        ]
    ]

/// "3:05pm → 3:40pm · 35 min" rows, with an optional delete button.
let sessionList (sessions: ScreenSession list) (now: DateTime) (onRemove: (string -> unit) option) =
    if List.isEmpty sessions then Html.p [ prop.className "empty-note"; prop.text "No screen time yet today 🌞" ]
    else
        Html.div [
            prop.className "st-list"
            prop.children [
                for s in sessions ->
                    Html.div [
                        prop.className "st-row"
                        prop.children [
                            Html.span [ prop.className "st-dot"; prop.text (if s.stop.IsNone then "🔴" else "📺") ]
                            Html.span [ prop.className "st-times"
                                        prop.text (sprintf "%s → %s" (Screen.clock s.start) (s.stop |> Option.map Screen.clock |> Option.defaultValue "now")) ]
                            Html.span [ prop.className "st-mins"; prop.text (Screen.label (Screen.minutesOf now s)) ]
                            if s.addedBy = "parent" then Html.span [ prop.className "st-by"; prop.text "added by grown-up" ]
                            match onRemove with
                            | Some f -> Html.button [ prop.className "btn btn-small st-del"; prop.text "✕"; prop.title "Remove"; prop.onClick (fun _ -> f s.id) ]
                            | None -> Html.none
                        ]
                    ]
            ]
        ]

/// Last 7 days as bars, with a dashed line at the daily allowance.
let weekChart (days: (string * int) list) (limit: int) =
    let top = int (float (max 30 (max limit (days |> List.map snd |> List.fold max 0))) * 1.15)
    let names = [| "Sun"; "Mon"; "Tue"; "Wed"; "Thu"; "Fri"; "Sat" |]
    let column (d: string, m: int) =
        let date = DateTime(int (d.Substring(0, 4)), int (d.Substring(5, 2)), int (d.Substring(8, 2)))
        Html.div [
            prop.className "st-col"
            prop.children [
                Html.div [ prop.className "st-val"; prop.text (if m = 0 then "–" else Screen.label m) ]
                Html.div [
                    prop.className "st-barbox"
                    prop.children [
                        if limit > 0 then
                            Html.div [ prop.className "st-lim"; prop.style [ style.bottom (length.percent (float limit / float top * 100.0)) ] ]
                        Html.div [ prop.className "st-bar"
                                   prop.style [ style.height (length.percent (float m / float top * 100.0))
                                                style.backgroundColor (colourFor m limit) ] ]
                    ]
                ]
                Html.div [ prop.className "st-day"; prop.text names.[int date.DayOfWeek] ]
            ]
        ]
    Html.div [
        prop.children [
            if limit > 0 then
                Html.p [ prop.className "st-week-key"; prop.text (sprintf "Red dashed line = daily limit (%s)" (Screen.label limit)) ]
            Html.div [ prop.className "st-week"; prop.children (days |> List.map column) ]
        ]
    ]
