<h1 align="center">Capy Swarm</h1>

<p align="center">
  <strong>Grow the herd. Outrun the chaos.</strong><br>
  A portrait herd-survival game built with Unity 6 and C#.
</p>

<p align="center">
  <img alt="Unity 6" src="https://img.shields.io/badge/Unity_6-000000?style=for-the-badge&logo=unity&logoColor=white">
  <img alt="C Sharp" src="https://img.shields.io/badge/C%23-512BD4?style=for-the-badge&logo=dotnet&logoColor=white">
  <img alt="Universal Render Pipeline" src="https://img.shields.io/badge/URP-17.5-222C37?style=for-the-badge&logo=unity&logoColor=white">
  <img alt="iOS" src="https://img.shields.io/badge/iOS-000000?style=for-the-badge&logo=apple&logoColor=white">
  <img alt="NUnit" src="https://img.shields.io/badge/Tests-NUnit-22B573?style=for-the-badge">
</p>


## About

Capy Swarm is a mobile survival game about turning one capybara into a stampeding herd. Players
collect food, recruit capybaras, battle rival animal groups, gather coins, and combine evolving
abilities while surviving increasingly dangerous runs.

Six themed arenas add distinct layouts, hazards, enemy mixes, and progression goals. Each run feeds
into high scores, arena unlocks, rank progression, missions, achievements, and cosmetic skins.

## Gameplay

- Grow and steer a responsive capybara formation through portrait-oriented arenas
- Overpower smaller rival herds while avoiding larger groups and environmental hazards
- Build around six abilities with five tiers and named evolution stages
- Survive escalating Battle runs with lives, rival pressure, and evolving abilities
- Unlock six arenas, complete missions and achievements, climb ten ranks, and collect skins
- Play with mobile-first controls, safe-area support, and a reduced-motion option

## Technical Highlights

- Seedable fixed-step simulation for repeatable demo and test runs
- Engine-independent rules for formation math, progression, saves, abilities, and run state
- Explicit gameplay orchestration across input, bots, spawning, collisions, abilities, and round flow
- Data-driven definitions for arenas, enemies, missions, skins, ranks, and ability evolution
- Reusable pools for herd followers, pickups, and short-lived ability effects
- Unity editor builders for repeatable scenes, prefabs, imports, settings, and content catalogs
- Freshness audits that rebuild selected procedural outputs in memory and detect generator drift
- NUnit coverage across engine-independent logic, Unity EditMode integration, and PlayMode flows

## Architecture

The codebase separates deterministic game rules from Unity presentation and lifecycle concerns.
The core layer owns configuration, progression, save normalization, formation math, and gameplay
decisions that can run under plain .NET. Runtime components connect those rules to scenes, input,
rendering, audio, UI, and Unity's frame lifecycle. Editor tooling recreates authored content from
code instead of depending on undocumented Inspector state.

```text
Assets/CapySwarm/Scripts/Core/     Engine-independent game rules and state transitions
Assets/CapySwarm/Scripts/Runtime/  Unity gameplay, services, UI, and presentation
Assets/CapySwarm/Scripts/Editor/   Scene builders, importers, and editor utilities
Assets/CapySwarm/Tests/EditMode/   Unity-facing behavior and integration tests
Assets/CapySwarm/Tests/PlayMode/   Runtime interaction and gameplay-flow tests
devtools/dotnet/                   Engine-free NUnit test project
Packages/                          Unity package manifest and lockfile
```

## Built With

- [Unity 6](https://unity.com/) with the Universal Render Pipeline
- [C#](https://learn.microsoft.com/dotnet/csharp/) for gameplay, tooling, and tests
- [Unity Input System](https://docs.unity3d.com/Packages/com.unity.inputsystem@1.19/manual/index.html) for touch and routed input
- [NUnit](https://nunit.org/) and the Unity Test Framework

## Testing

Tests are organized by feedback speed and dependency on the Unity engine:

- **Engine-independent tests** compile the core C# sources directly under .NET and cover deterministic game rules, progression, saves, abilities, and state transitions.
- **Unity EditMode tests** cover editor tooling and synchronous Unity-object behavior without entering Play Mode.
- **Unity PlayMode tests** cover frame-driven lifecycles, selected scene flows, input paths, runtime wiring, and deterministic gameplay scenarios.

Run the engine-independent suite with:

```bash
dotnet test devtools/dotnet/CapySwarm.Tests.Logic.csproj
```

The portable suite runs without a Unity installation.

## Project Status

Capy Swarm is in active pre-release development. This repository includes gameplay, editor,
Unity-test, and portable engine-independent C# source.

Copyright © 2026 Cody Holm. All rights reserved.

No license is granted to copy, modify, distribute, sublicense, publish, or create derivative works from this code or other repository contents.
