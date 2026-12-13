/// "I'm bored!" — a button that deals a random screen-free challenge.
/// Creative, brainy, active, kind and team-up ideas. Team-ups pay BOTH kids,
/// so working together beats fighting. Pure — unit tested on .NET.
module QuestWorld.Bored

open System
open QuestWorld.Domain

type Idea =
    { id: string
      icon: string
      title: string
      howTo: string
      kind: string   // Create | Brain | Move | Build | Kind | Explore
      team: bool     // a challenge for both kids together
      minutes: int }

let private idea id icon title howTo kind team minutes =
    { id = id; icon = icon; title = title; howTo = howTo; kind = kind; team = team; minutes = minutes }

let ideas : Idea list =
    [ // 🎨 Create
      idea "b-comic" "💬" "Make a 4-box comic" "Fold a page into 4. Draw a funny story with a twist at the end." "Create" false 20
      idea "b-monster" "👾" "Invent a monster" "Draw it, name it, and write 3 facts: what it eats, where it lives, its secret power." "Create" false 15
      idea "b-shadow" "🔦" "Shadow puppet show" "Use your hands or cut-out shapes and a torch. Put on a show for a grown-up." "Create" true 25
      idea "b-song" "🎤" "Write a silly song" "Pick a tune you know and make up new words about the dog, dinner or school." "Create" false 15
      idea "b-nature-art" "🍂" "Nature art" "Collect leaves, sticks and flowers outside. Make a face or animal on the ground. Take a photo!" "Create" false 20
      idea "b-movie" "🎬" "Make a mini movie plan" "Draw 6 scenes for a movie starring your toys. Then act it out." "Create" true 30
      idea "b-card" "💌" "Make a surprise card" "Make a card for someone in the family. Hide it where they'll find it." "Create" false 15
      idea "b-mag" "🗞️" "Family newspaper" "Write the front page: today's news, the weather, a joke and a 'reporter' photo drawing." "Create" true 30
      idea "b-dance" "💃" "Invent a dance" "Make up a dance with 5 moves and a name. Teach it to someone." "Create" true 15
      // 🧠 Brain
      idea "b-riddles" "❓" "Riddle swap" "Each make up 3 riddles. Take turns trying to solve them." "Brain" true 15
      idea "b-alphabet" "🔤" "A to Z hunt" "Find something in the house for every letter A to Z. Write them down." "Brain" false 20
      idea "b-code" "🔐" "Secret code" "Invent a code (A=1, B=2… or symbols). Write a secret message for someone to crack." "Brain" true 20
      idea "b-map" "🗺️" "Treasure map" "Hide a treasure, draw a map with clues, and let someone find it." "Brain" true 25
      idea "b-maths-shop" "🧮" "Pretend shop" "Price 10 things from the pantry. Take turns buying with play money. Work out the change." "Brain" true 25
      idea "b-memory" "🧠" "Memory tray" "Put 12 things on a tray. Look for 1 minute, cover it, and write down all you remember." "Brain" true 10
      idea "b-20q" "🤔" "20 questions" "Think of an animal. The other person can ask 20 yes/no questions to guess it." "Brain" true 15
      idea "b-would" "⚖️" "Would you rather" "Make up 10 'would you rather' questions. Ask the family at dinner." "Brain" false 15
      idea "b-fact" "📚" "Become an expert" "Pick an animal. Find 5 amazing facts in a book and teach the family." "Brain" false 25
      // 🏃 Move
      idea "b-obstacle" "🧗" "Obstacle course" "Build a backyard course with 6 stations. Time each other, then try to beat it." "Move" true 30
      idea "b-olympics" "🥇" "Backyard Olympics" "Invent 4 silly events (sock throw, crab walk race…). Make medals out of paper." "Move" true 30
      idea "b-yoga" "🧘" "Animal yoga" "Do 8 animal poses: frog, cat, dog, flamingo, snake… hold each for 10 seconds." "Move" false 10
      idea "b-ball" "⚽" "100 kicks or catches" "Count 100 catches, kicks or bounces. Can you do it without dropping?" "Move" false 15
      idea "b-freeze" "🥶" "Freeze dance" "One person runs the music, everyone else freezes when it stops. Swap turns." "Move" true 15
      idea "b-chalk" "🖍️" "Chalk game" "Draw hopscotch or a chalk maze on the path and play it." "Move" false 20
      idea "b-dog-walk" "🐕" "Dog training school" "Teach the dog (or a teddy) a new trick. Practise 10 times with lots of praise." "Move" false 15
      // 🧱 Build
      idea "b-fort" "🏰" "Build a blanket fort" "Chairs + blankets + pegs. Give it a name and a secret password." "Build" true 30
      idea "b-tower" "🗼" "Tallest tower" "Use cups, blocks or books. How tall can it go before it falls?" "Build" true 15
      idea "b-boat" "⛵" "Boat that floats" "Make a boat from foil, bottle lids or sticks. Test it in a tub. How many coins can it hold?" "Build" false 20
      idea "b-plane" "✈️" "Paper plane contest" "Fold 3 different planes. Whose flies the furthest?" "Build" true 15
      idea "b-marble" "🎢" "Marble run" "Tape cardboard tubes to a wall or box so a marble rolls all the way down." "Build" true 30
      idea "b-lego-chal" "🧱" "Build challenge" "Build something with only 20 pieces: a vehicle, a creature or a house." "Build" false 20
      idea "b-cubby" "📦" "Box town" "Turn boxes into a shop, house or car. Decorate it." "Build" true 40
      // 💛 Kind
      idea "b-help-dinner" "🥕" "Dinner helper" "Ask the cook what you can do: wash veggies, set the table or make a menu card." "Kind" false 20
      idea "b-compliments" "🌟" "Compliment jar" "Write a nice thing about each person in the family on paper. Put them in a jar." "Kind" false 15
      idea "b-tidy-race" "🧺" "Tidy-up race" "Set a 10-minute timer. Tidy one room together. Beat the timer!" "Kind" true 10
      idea "b-thank" "🙏" "Thank-you note" "Write a thank-you note to a teacher, coach or grandparent." "Kind" false 15
      idea "b-sibling-help" "🤝" "Helper hour" "Ask your brother or sister what they want to play. Play their game for 20 minutes." "Kind" true 20
      idea "b-pet" "🐾" "Pet spa day" "Brush the dog, fill the water bowl and make it a comfy bed." "Kind" false 15
      // 🔍 Explore
      idea "b-scavenger" "🔍" "Backyard scavenger hunt" "Find: something round, something soft, a feather, 3 colours of leaves, a bug (just look!)." "Explore" true 20
      idea "b-bug" "🐞" "Bug detective" "Find 5 different minibeasts outside. Draw each one. Don't touch them!" "Explore" false 20
      idea "b-cloud" "☁️" "Cloud spotting" "Lie down and find 5 shapes in the clouds. Draw your favourite." "Explore" true 10
      idea "b-experiment" "🧪" "Kitchen science" "Ask a grown-up: baking soda + vinegar volcano, or float/sink test with 10 things." "Explore" true 20
      idea "b-garden" "🌱" "Plant something" "Plant a seed or a cutting in a cup. Draw how it looks on day 1." "Explore" false 15
      idea "b-senses" "👂" "Sound map" "Sit outside for 3 minutes, eyes closed. Draw a map of every sound you hear." "Explore" false 10
      idea "b-shadow-time" "🕰️" "Shadow clock" "Stand a stick in the ground. Mark its shadow every hour today. What happens?" "Explore" false 15 ]

let kindLabel = function
    | "Create" -> "🎨 Get creative"
    | "Brain" -> "🧠 Brain power"
    | "Move" -> "🏃 Get moving"
    | "Build" -> "🧱 Build it"
    | "Kind" -> "💛 Be kind"
    | "Explore" -> "🔍 Explore"
    | k -> k

let tryIdea (id: string) = ideas |> List.tryFind (fun i -> i.id = id)

// ------------------------------------------------------------ rules

let soloCoins, soloXp = 5, 10
let teamCoins, teamXp = 8, 15
/// Only the first 3 each day pay out, so it stays about fun, not farming.
let dailyPaid = 3

let whenRule (data: AppData) = data.boredWhen |> Option.defaultValue "holidays"

/// Is the "I'm bored!" button showing today?
let isOn (data: AppData) (today: DateTime) =
    match whenRule data with
    | "off" -> false
    | "always" -> true
    | "weekends" -> Schedule.isSchoolHoliday today || Schedule.weekdayIndex today >= 5
    | _ -> Schedule.isSchoolHoliday today

let private dayKey (d: DateTime) = d.ToString("yyyy-MM-dd")

let doneToday (data: AppData) (userId: string) (today: DateTime) =
    data.bored |> Option.defaultValue []
    |> List.filter (fun b -> b.userId = userId && b.day = dayKey today)

let paidLeft (data: AppData) (userId: string) (today: DateTime) =
    max 0 (dailyPaid - (doneToday data userId today |> List.filter (fun b -> b.coins > 0) |> List.length))

/// Deal a random idea this child hasn't done today (and isn't `skip`).
/// Team ideas only when there's someone to team up with.
let pick (rng: Random) (data: AppData) (userId: string) (today: DateTime) (skip: string list) (canTeam: bool) : Idea =
    let done' = doneToday data userId today |> List.map (fun b -> b.ideaId)
    let pool =
        ideas |> List.filter (fun i -> (canTeam || not i.team) && not (List.contains i.id done') && not (List.contains i.id skip))
    let pool = if List.isEmpty pool then ideas |> List.filter (fun i -> canTeam || not i.team) else pool
    pool |> List.item (rng.Next(List.length pool))

/// The other children, for team-ups.
let teammates (data: AppData) (userId: string) =
    data.users |> List.filter (fun u -> u.role = Child && u.id <> userId)

/// Child taps "We did it!". Pays the child (and every teammate for team ideas),
/// up to the daily limit each. Returns the new data and the coins this child got.
let finish (data: AppData) (userId: string) (ideaId: string) (now: DateTime) : AppData * int =
    match tryIdea ideaId with
    | None -> data, 0
    | Some i ->
        let day = dayKey now
        let mates = if i.team then teammates data userId |> List.map (fun u -> u.id) else []
        let everyone = userId :: mates
        let existing = data.bored |> Option.defaultValue []
        let coins, xp = if i.team then teamCoins, teamXp else soloCoins, soloXp
        let records, paid =
            everyone
            |> List.fold (fun (recs: BoredDone list, paid: Map<string, int>) uid ->
                let id = sprintf "%s|%s|%s" ideaId uid day
                if existing |> List.exists (fun b -> b.id = id) then recs, paid
                else
                    let c = if paidLeft data uid now > 0 then coins else 0
                    { id = id; ideaId = ideaId; userId = uid; day = day
                      teamWith = (if i.team then Some (everyone |> List.filter ((<>) uid) |> String.concat ",") else None)
                      coins = c; doneAt = now.ToString("yyyy-MM-dd HH:mm") } :: recs,
                    paid.Add(uid, c)) ([], Map.empty)
        let users =
            data.users
            |> List.map (fun u ->
                match paid.TryFind u.id with
                | Some c when c > 0 -> { u with coins = u.coins + c; xp = u.xp + xp }
                | _ -> u)
        { data with users = users; bored = Some (existing @ List.rev records) },
        paid.TryFind userId |> Option.defaultValue 0
