\# MyVTT (Unity) – Experimental Virtual Tabletop



\## Overview

MyVTT is an experimental Unity-based Virtual Tabletop project focused on \*\*data-driven gameplay systems\*\*, UI architecture, and real-time interaction rather than on visual polish or content completeness.



The project is being developed both as a learning environment and as a foundation for a future private Virtual Tabletop usable during gameplay sessions with friends.



---



\## Core Focus

The main emphasis of the project is on \*\*data flow, system integration, and interaction between gameplay modules\*\*, including:



\- structured data exchange between independent game systems

\- UI-driven interaction with live game state

\- physics-based gameplay elements influencing deterministic outcomes

\- extensible player and actor data models



Visual presentation is intentionally secondary to system behavior and architecture.



---



\## Implemented Systems (Current State)



The project already contains multiple \*\*fully functional core systems\*\*, including:



\### Physics-Based Dice System

\- dice are thrown using real mouse input and Unity physics

\- results are derived from the \*\*physical outcome\*\*, not random number generation

\- dice rolls can be triggered manually or via a dice cup

\- roll results are read programmatically and exposed to game logic

\- results are designed to be usable in mathematical formulas and rule processing



\### Player \& Actor Data System

\- player and NPC data stored as JSON

\- editable character sheets with live data binding

\- character statistics (HP, initiative, attributes, etc.) are:

&nbsp; - editable

&nbsp; - persisted

&nbsp; - propagated to other game systems

\- multiple actors can be displayed simultaneously

\- systems react automatically to data changes (observer-style behavior)



\### UI \& Table Interaction

\- interactive tabletop grid

\- placeable player tokens and independent actors

\- dynamic Actor Bar displaying active entities

\- initiative bar driven by character statistics

\- automatic UI refresh when actors or data change

\- grouping of actors and entities

\- working in-game settings menu



All systems are designed to \*\*communicate through shared data\*\*, not hardcoded dependencies.



---



\## Current Technical Challenge

The main active development area is \*\*native PDF integration\*\*.



The goal is to:

\- load rulebooks directly into the game

\- render pages at runtime using \*\*pdfium\*\*

\- enable fast searching and reference during gameplay



Current state:



The PDF system is \*\*not yet stable\*\* and may cause editor crashes during experimentation.



---



\## Educational \& Experimental Nature

This repository represents an \*\*experimental and educational workflow\*\*.



As a result:

\- some systems evolved organically

\- code structure reflects iterative experimentation

\- comments and conventions may vary between files

\- certain areas intentionally prioritize exploration over cleanup



This is a conscious design choice to support learning through implementation, failure analysis, and refactoring.



---



\## Repository Scope

This repository is intentionally \*\*code-focused\*\*.



Large graphical assets and high-resolution content are excluded to:

\- keep the repository lightweight

\- reduce noise unrelated to system architecture

\- emphasize gameplay logic and data handling



Missing assets may result in placeholder visuals when opening the project in Unity.



---



\## What This Project Is NOT

\- ❌ a finished game

\- ❌ a production-ready Virtual Tabletop

\- ❌ a polished Unity asset

\- ❌ a UI or graphics showcase



This project is a \*\*technical sandbox and evolving system prototype\*\*.



---



\## Notes for Reviewers

If you are browsing this repository:



\- focus on system interaction rather than presentation

\- expect unfinished or evolving components

\- the most interesting part is \*\*how data and systems interact\*\*, not final visuals



