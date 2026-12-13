# Campus Facilities & Equipment Reservation System

A simple C# **WinForms (.NET 10)** desktop app for reserving library study rooms, sports fields, labs, halls and equipment. It uses **6 GoF design patterns**.

## How to run

1. Open `CampusReservation.sln` in **Visual Studio Community** (with the *.NET desktop development* workload and the .NET 10 SDK).
2. Press **F5** and pick a user. The app starts with sample data (below).
3. Ali (admin) can add more users in the **Users** tab and more resources in the **Catalog** tab.

| User | Role | Trainings | What they can do |
|---|---|---|---|
| Ali | Admin | - | Cannot book. Adds users and resources, approves or rejects requests (including lab safety reviews), front desk, calendar import and reports |
| ZIAD | Student | - | Books library study rooms and sports fields, up to 2 hours |
| Ahmed | Student | - | Same as ZIAD |
| Dr. Marco | Faculty | Lab Safety | Books labs, halls and equipment, up to 4 hours |
| huessin | Staff / TA | - | Books halls and equipment, up to 4 hours; works the Front Desk (check-in, no-show, release unused) |

Teaching assistants use the **Staff** role.

Sample resources: Study Room A1 (capacity 4), Study Room A2 (8, not accessible), Football Field (22), Squash Court (1), Chemistry Lab, Computer Lab, Lecture Hall H1, Meeting Hall H2 (maintenance tomorrow 10:00-14:00), Portable Projector, 3D Printer (needs 3D Printing training).

Sample bookings: ZIAD in Study Room A1 now (try check-in); Ahmed in Study Room A2 two hours ago (try release unused); Ahmed in Squash Court tomorrow 16-18 (it is full, try the waitlist); Dr. Marco's Chemistry Lab (Safety Review) and Lecture Hall H1 (Pending Approval) tomorrow; two cancelled bookings by Ahmed (cancellation report).

Data is kept in memory and resets to the sample data when the app restarts.

## Files

```
CampusReservation/
  Program.cs                          the whole program: models, booking service, login and main screens
  Patterns/1_Singleton.cs             DataStore (the one shared copy of the data + sample data)
  Patterns/2_FactoryMethod.cs         ResourceCreator and one creator per resource type
  Patterns/3_Adapter.cs               CalendarAdapter for the external calendar
  Patterns/4_Observer.cs              SlotNotifier, WaitlistEntry, ActivityLogObserver
  Patterns/5_State.cs                 reservation states
  Patterns/6_ChainOfResponsibility.cs booking checks
docs/diagrams/                        UML diagrams (PNG + PlantUML sources)
```

## Requirements covered

| Module | Where |
|---|---|
| Accounts, roles & eligibility | Login by role; `RoleCheck` (who can book what, admin cannot book), `TrainingCheck`, `DurationCheck` (2h students, 4h others) |
| Accounts (admin) | **Users** tab (Ali): add and edit users, roles and trainings |
| Resource catalog & hierarchy | **Catalog** tab (Ali): add/edit building → resource, capacity, features, owner, hours, accessibility, maintenance |
| Search, availability & reservations | **Search & Book**: filter by type, capacity, equipment, accessibility, date and hours; Available column; bookings allowed until the resource's capacity is full (Available shows places left), then `ConflictCheck` refuses; **My Reservations** → Modify |
| Approval rules & lifecycle | Study rooms, fields and equipment are instant; halls need approval; labs go to safety review; **Requests** tab (Ali): approve, reject, cancel |
| Waitlists, check-in & notifications | Join waitlist; when a slot reopens only still-eligible users are notified, with their place in a first-come, first-served queue; check-in; **Front Desk**: no-show and release unused |
| Calendar sync & reports | **Calendar** tab: daily schedule, export; Ali also imports events and sees utilization and frequent-cancellation reports |

## The 6 design patterns (matrix)

2 creational + 1 structural + 3 behavioral, so all three GoF categories are covered.

| Pattern (category) | Design problem | Participating classes | Usage scenario | Benefit / trade-off |
|---|---|---|---|---|
| Singleton (Creational) | Every screen needs the same data | `DataStore` (used by `BookingService`, checks, forms) | ZIAD books Study Room A1; Ali sees it in Requests | One source of truth / global state is harder to test |
| Factory Method (Creational) | Each resource type has its own rules (who can book, approval, training) | `ResourceCreator`; `StudyRoomCreator`, `SportsFieldCreator`, `LabCreator`, `HallCreator`, `EquipmentCreator`; products `StudyRoom`, `SportsField`, `Lab`, `Hall`, `Equipment` | Ali adds "Physics Lab" in Catalog | New type = one creator, no UI change / one extra class per type |
| Adapter (Structural) | The external calendar uses a different text format | `ICalendarService` (target), `CalendarAdapter`, `LegacyCampusCalendar` (adaptee) | Ali imports a seminar; Lecture Hall H1 is blocked | UI never sees the foreign format / extra conversion layer |
| Observer (Behavioral) | Waiting users must be told when a slot reopens | `SlotNotifier` (subject), `ISlotObserver`, `WaitlistEntry`, `ActivityLogObserver` | ZIAD waits for the full Squash Court; Ahmed cancels; ZIAD is notified (#1 in queue) | Loose coupling / observers must be detached |
| State (Behavioral) | Allowed actions depend on the booking stage | `Reservation` (context), `IReservationState`, `ReservationStateBase`, 7 state classes | Marco books a lab (Safety Review); Ali approves (Confirmed) | Illegal transitions refused automatically / more classes |
| Chain of Responsibility (Behavioral) | A booking needs several independent checks | `BookingHandler`; `TimeCheck`, `RoleCheck`, `TrainingCheck`, `DurationCheck`, `HoursCheck`, `ConflictCheck` | ZIAD tries a lab or 3 hours and is refused | Add/reorder checks freely / only first failure is reported |

## Diagrams (`docs/diagrams/`)

- `full_class_diagram.png`: all major classes grouped by pattern (UI, Services and Models are in `Program.cs`)
- `singleton.png`, `factory.png`, `adapter.png`, `observer.png`, `state.png`, `lifecycle.png`, `chain.png`: one per pattern with its concrete participants
- `roles.png`: what each user can book and do
- `database.png`: the in-memory data model (tables, fields, relationships)

## Demo scenarios

1. **Singleton:** ZIAD books Study Room A1. Log in as Ali → **Requests**: the booking is there, because every screen reads `DataStore.Instance`. Users Ali adds in **Users** also appear on the login screen.
2. **Factory Method:** Ali → **Catalog** → type *Lab*, name "Physics Lab", building "Science Building" → **Add new**. The log shows `LabCreator`: only Faculty can book it, with Lab Safety training and safety review.
3. **Adapter:** Ali → **Calendar & Reports** → **Import events**. The schedule shows the seminar and Dr. Marco can no longer book Lecture Hall H1 tomorrow 14-16.
4. **Observer:** Ahmed already has Squash Court (capacity 1) tomorrow 16-18. ZIAD → search tomorrow 16-17 → Squash Court shows *Full* → **Join waitlist**. Ahmed → **My Reservations** → cancel. ZIAD logs in again and gets the notification, with his place in the queue.
5. **State:** Dr. Marco books Computer Lab tomorrow 10-11 → *Safety Review*. Ali → **Requests** → **Approve** → *Confirmed*. Approving again is refused.
6. **Chain of Responsibility:** ZIAD tries Computer Lab (role), 3 hours (duration); Dr. Marco tries the 3D Printer (training), Meeting Hall H2 tomorrow 10-12 (maintenance), Computer Lab at 08:00 (hours); anyone tries a slot that is full (capacity). Each check gives its own message.
