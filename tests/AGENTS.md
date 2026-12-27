# AGENTS.md

## Coding Conventions

All test classes should have xml comments with a brief summary explaining what the class is testing. Example: it tests aspects being inherited.
All tests classes names should match ClassNameTests pattern.
All tests should use //given //when //then pattern and their names should follow MethodName_Should_Do_When_Condition pattern.
Only public classes should be tested. Do not use InternalsVisibleTo to test internal classes.

