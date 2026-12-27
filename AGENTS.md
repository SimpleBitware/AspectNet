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
`tests/SimpleBitware.AspectNet.Tests.Library` folder contains an intermediary test library using the base test library. This is to test the behaviour of inherited weaved classes
`tests/SimpleBitware.AspectNet.Tests.End2End` folder contains the actual tests for weaved classes
`tests/SimpleBitware.AspectNet.Tests.Compatibility` this project tests if weaved classes are compatible with the oldest .net framework supported (.netstandard2.0)

## Getting Started

Compile and run all tests.

## Coding Conventions

Use industry best practices such as:
- SOLID principles
- DRY
All public classes under /src folder and their public members should have meaningful names and be documented with XML comments.
Use ModuleCache and cached or pre-calculated references to methods/properties types etc
Do not use "magic strings". Use build-in constants where possible or create them.

All tests classes names should match ClassNameTests pattern.
All tests should use //given //when //then pattern and their names should follow MethodName_Should_Do_When_Condition pattern.
Only public classes should be tested. Do not use InternalsVisibleTo to test internal classes.


## Known Constraints

Build task and IL weaver should be .netstandard2.0 compatible.
