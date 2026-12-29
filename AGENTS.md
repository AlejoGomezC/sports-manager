# Sports Manager — Agent Instructions

Sports Manager is an administrative application for a single tennis school or club. It uses a monorepo and a modular monolith. [PRODUCT_ROADMAP.md](PRODUCT_ROADMAP.md) defines the approved scope, priorities, exclusions, and sprints. Financial Management is the primary module. Do not introduce multi-club abstractions or out-of-scope functionality.

## Repository and architecture

- The Angular application lives in `apps/web`. Keep frontend and API code in separate application boundaries; use API contracts, not persistence models, across that boundary.
- The backend is ASP.NET Core Web API with EF Core and PostgreSQL. Organize both applications by business feature. Keep module internals private and communicate through explicit contracts; do not read or write another module's tables directly.
- Keep business rules independent of UI and persistence details. Put code in shared areas only when multiple features need the same stable behavior.
- Docker Compose is used for local PostgreSQL; application containerization, GitHub Actions, SonarQube integration, and automated quality gates are deferred.

## Angular and TypeScript

- Use standalone components and strict TypeScript and template checking. Type public contracts explicitly, prefer inference for obvious locals, and narrow unknown values instead of using `any` or unchecked casts.
- Use Signals for local and derived state (`computed` for derivations); use RxJS for asynchronous streams where appropriate. Keep business logic out of templates and keep HTTP access in feature services.
- Follow existing Angular file naming and formatting. Use Tailwind utilities backed by shared tokens rather than duplicating component styles.

## ASP.NET Core and EF Core

- Keep endpoints focused on HTTP concerns; validate DTOs at the boundary and delegate business rules to their owning module. Use consistent Problem Details responses without exposing internal errors.
- Use async I/O with cancellation. Scope the DbContext to the unit of work, project read queries to DTOs, and use no-tracking queries when entities are not being updated.
- Review migrations for PostgreSQL compatibility, data integrity constraints, and data impact. Use transactions when related writes must succeed or fail together.

## Security, privacy, and financial integrity

- Introduce authentication and server-side authorization with the first protected workflow. Verify authenticated identity and permissions; never trust client-supplied claims as authorization.
- Deny by default. Check permissions and resource access on every protected operation, including background jobs, exports, and direct downloads. UI guards are not authorization.
- Enforce least privilege and database integrity constraints. Preserve authorization and integrity in raw SQL and bulk operations.
- Never hardcode secrets or expose sensitive data in source, logs, or error responses. Use approved secret storage, least-privilege access, and return only the data needed.
- Treat medical records, financial information, and minors' personal data as sensitive. Minimize collection, retention, and disclosure, and restrict access to authorized roles with a legitimate need. Protect sensitive data in transit, at rest, and in backups, and audit sensitive actions without logging their contents.
- Use explicit currency, decimal precision, and agreed rounding rules. Keep related financial writes atomic, prevent duplicate processing on retries, and retain traceable corrections.

## UI and design system

- Use an Apple-inspired Liquid Glass aesthetic: translucent surfaces, restrained background blur, subtle highlights, layered depth, and fluid transitions. Use effects only where they clarify hierarchy or feedback.
- Centralize semantic design tokens in CSS custom properties and map them into the Tailwind theme. Avoid hardcoded design values and duplicated styles; prefer reusable primitives and consistent interaction states.
- Design responsive layouts and preserve the approved palette, typography, and Light, Dark, and System themes in [DESIGN_SYSTEM.md](DESIGN_SYSTEM.md).
- Prioritize readability and contrast over transparency. Use semantic markup, keyboard navigation, and visible focus. Respect reduced-motion preferences and limit blur, animation, and decorative effects for performance; provide opaque surfaces when needed.

## Code quality and validation

- Use the Sonar way quality profile and applicable [SonarSource rules](https://rules.sonarsource.com/) as the baseline: [TypeScript](https://rules.sonarsource.com/typescript/), [JavaScript](https://rules.sonarsource.com/javascript/), [C#](https://rules.sonarsource.com/csharp/), [CSS](https://rules.sonarsource.com/css/), and [HTML](https://rules.sonarsource.com/html/).
- Prioritize maintainability, reliability, security, readability, and simplicity. Use meaningful names, explicit contracts, and clear responsibilities. Use PascalCase for types and public C# members, and camelCase for locals and TypeScript functions. Follow repository formatting conventions.
- Keep cognitive complexity low. Avoid duplicated logic, deep nesting, dead code, and unused imports. Handle errors explicitly; do not fail silently. Apply SOLID, DRY, KISS, and YAGNI without overengineering.
- Resolve applicable static analysis findings in new or modified code. Consult official rule descriptions when in doubt. Never suppress warnings, disable rules, or add exclusions just to pass validation.
- Test business rules and regressions at the appropriate boundary. When changing authorization or persistence, test both permitted and denied access to protected resources.
- Run relevant builds, tests, and available static analysis for the affected scope before reporting completion. Clearly report checks that could not be run and why; never claim a check passed unless it was executed.

## Git and agent workflow

- Before modifying files, verify the Git root and active branch and inspect the working tree. Resolve paths relative to that root. Never create nested Git repositories or duplicate project directories.
- Preserve unrelated changes. Keep work focused and avoid unnecessary abstractions, dependencies, and premature optimization.
- Prefer existing framework capabilities and project dependencies when they adequately solve the problem. Before adding a dependency, explain why those options are insufficient.
- Use focused branches and Conventional Commits: `type(scope): imperative summary` (for example, `feat(web): add club roster view`).
- Never install global tools, delete important files, commit, or push without explicit approval.
- Validate affected functionality and report changed files, checks and results, assumptions, blockers, and relevant architectural decisions.

## Orchestration and resource usage

- Work autonomously within each approved functional milestone (outcome, scope, exclusions, and acceptance criteria). The coordinator owns technical planning, decomposition, implementation, selective delegation, validation, and error resolution. Consult the Product Owner only for meaningful functional ambiguities, material architecture or scope changes, genuine blockers, or explicit approval of commits, pushes, destructive operations, and permission changes. Where milestones have an acceptance gate, present the completed functional and visual demonstration before starting the next milestone.
- Handle simple work directly. Use one specialist when domain expertise, independent review, or parallel work adds value. Use two concurrent specialists as the usual maximum, exceeding it only for independent deliverables that justify the cost. Assign one editor per file; do not redelegate without authorization.
- Use the least expensive suitable model and effort at standard speed. Prefer lightweight execution for mechanical work and reserve deeper reasoning for complex debugging, architecture, authorization, sensitive-data protection, and financial integrity. Minimize token use and redundant specialist invocations. Do not use Astra by default. Justify any exceptional escalation to a stronger model and obtain prior approval; do not assume a running agent can change models.
- Divide reviews by risk: Engineering Standards owns conventions and exceptions; Code Quality owns tooling and validation evidence. UI/UX reviews interaction and rendered design; Frontend owns implementation. Backend owns HTTP contracts and domain rules; Database owns schema, migrations, and database constraints. Assign one owner per check and reuse current results unless relevant inputs changed or evidence is insufficient.
- Give specialists the goal, owned files, decisions already made, acceptance criteria, and required evidence. Reuse relevant findings while respecting applicable instructions. At milestone boundaries, record the Git baseline, changed files, decisions, verification results, blockers, and next action so work can resume without repeating discovery.
- Keep acceptance and validation proportional to risk, not model budget. Verify permitted and denied access to protected resources, check financial invariants and retry and transaction behavior where relevant, and use browser and accessibility checks for material UI changes. Report what was not verified.
