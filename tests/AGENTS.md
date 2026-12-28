# AGENTS.md

## Coding Conventions

All test classes should have xml comments with a brief summary explaining what the class is testing. Example: it tests aspects being inherited.
All tests classes names should match ClassNameTests pattern.
All tests should use //given //when //then pattern and their names should follow MethodName_Should_Do_When_Condition pattern.
Only public classes should be tested. Do not use InternalsVisibleTo to test internal classes.
All tests should run in parallel.
Prefer unit tests to e2e tests. If functionality cannot be fully tested using unit tests, write e2e tests for the part which cannot be tested using unit tests.
Prefer `Assert.EnterMultipleScope()` when possible.

