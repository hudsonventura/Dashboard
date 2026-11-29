# Workspace Instructions for AI Assistants (Gemini / LLMs)

**MANDATORY ON EVERY PROMPT:**
Before searching, listing, or reading source files across this repository, **read [`.agents/skills/dashboard-project-context/SKILL.md`](./.agents/skills/dashboard-project-context/SKILL.md) first**.

That skill contains the complete architectural map, data flows, configuration schema, services, ViewModels, Views, and conventions for this `Dashboard` (.NET 10 / Avalonia 12) project so you do **not** need to re-analyze the entire project on every iteration.

## Workflow Rules
1. **Read the skill first:** Load `.agents/skills/dashboard-project-context/SKILL.md` at the beginning of any task.
2. **Targeted reads only:** Only read or inspect specific source files that you actually need to edit or verify for the current request.
3. **Keep the skill up to date:** Whenever your changes add, remove, or rename files, alter models/configuration/DB schema, change timers/services, or modify major UI layouts, update `.agents/skills/dashboard-project-context/SKILL.md` before completing the task.
4. **Never commit secrets:** `appsettings.json` is gitignored and holds RTSP URLs and API credentials (`Solis`, `OpenWeather`); reference `Models/AppConfig.cs` for the schema instead of exposing secrets.
