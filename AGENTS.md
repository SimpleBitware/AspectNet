# AGENTS.md

## Purpose

This is a library which provide a build task and an IL weaver to enable Aspect Oriented Programming for .Net

## Technology Stack

It uses C# and Cecil for IL weaving

## Repository Structure

`src/SimpleBitware.AspectNet` folder contains the build task
`src/SimpleBitware.AspectNet.Abstractions` folder contains the abstractions needed to use aspects
`src/SimpleBitware.AspectNet.Attributes` folder contains ready to use aspects
`src/SimpleBitware.AspectNet.Cecil` folder contains the IL weaver
`tests/SimpleBitware.AspectNet.Tests.LibraryBase` folder contains a base test library using AspectNet
`tests/SimpleBitware.AspectNet.Tests.Library` folder contains an intermediary test library using the base test library. This is to test the behaviour of inherited woven classes
`tests/SimpleBitware.AspectNet.Tests.End2End` folder contains the actual tests for woven classes
`tests/SimpleBitware.AspectNet.Tests.Compatibility` this project tests if woven classes are compatible with the oldest .net framework supported (.netstandard2.0)

## Getting Started

Compile and run all tests.

## Coding Conventions

Use industry best practices such as:
- SOLID principles
- DRY

All public classes under /src folder and their public members should have meaningful names and be documented with XML comments.
Use ModuleCache and cached or pre-calculated references to methods/properties types etc
Do not use "magic strings". Use build-in constants where possible or create them.
Use one class/type per file. Avoid private classes/types.
Remove all unused usings.
Fix all warnings.
Prefer collection expression and initializer.
All files should end with an empty line.
All aspects should live under the SimpleBitware.AspectNet.Aspects namespace, while their implementation should live under the SimpleBitware.AspectNet.Aspects.[AspectName] namespace.

## Known Constraints

Do not guess. Ask when unsure.
Build task and IL weaver should be .netstandard2.0 compatible.
Agents should not change README.md unless instructed.
