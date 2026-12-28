# Sports Manager — Agent Instructions

Sports Manager is a sports club management SaaS. It uses a monorepo and a modular monolith.

## Repository and architecture

- The Angular application lives in `apps/web`. Keep frontend and API code in separate application boundaries; use API contracts, not persistence models, across that boundary.
- The planned backend is ASP.NET Core Web API with EF Core and PostgreSQL. Organize both applications by business feature. Keep module internals private and communicate through explicit contracts; do not read or write another module's tables directly.
- Keep business rules independent of UI and persistence details. Put code in shared areas only when multiple features need the same stable behavior.
- Docker, GitHub Actions, SonarQube integration, and automated quality gates are deferred.

## Angular and TypeScript

- Use standalone components and strict TypeScript and template checking. Type public contracts explicitly, prefer inference for obvious locals, and narrow unknown values instead of using `any` or unchecked casts.
- Use Signals for local and derived state (`computed` for derivations); use RxJS for asynchronous streams where appropriate. Keep business logic out of templates and keep HTTP access in feature services.
- Follow existing Angular file naming and formatting. Use Tailwind utilities backed by shared tokens rather than duplicating component styles.

## ASP.NET Core and EF Core

- Keep endpoints focused on HTTP concerns; validate DTOs at the boundary and delegate business rules to their owning module. Use consistent Problem Details responses without exposing internal errors.
- Use async I/O with cancellation. Scope the DbContext to the unit of work, project read queries to DTOs, and use no-tracking queries when entities are not being updated.
- Review migrations for PostgreSQL compatibility, tenant constraints, and data impact. Use transactions when related writes must succeed or fail together.

## Tenant isolation and security

- A tenant is an organization; a club belongs to an organization. Resolve tenant context on the server from authenticated identity and verified organization membership. Never trust a client-supplied tenant ID as authorization.
- Deny by default. Check tenant membership, permissions, and resource ownership on every tenant-scoped operation, including background jobs and exports. UI guards are not authorization.
- Scope reads and writes to the tenant. Use EF Core query filters as a safeguard and tenant-aware database constraints to prevent cross-tenant references. Preserve isolation in raw SQL and bulk operations.
- Never hardcode secrets or expose sensitive data in source, logs, or error responses. Use approved secret storage, least-privilege access, and return only the data needed.
- Treat medical records, financial information, and minors' personal data as sensitive. Minimize collection, retention, and disclosure, and restrict access to authorized roles with a legitimate need.

## UI and design system

- Use an Apple-inspired Liquid Glass aesthetic: translucent surfaces, restrained background blur, subtle highlights, layered depth, and fluid transitions. Use effects only where they clarify hierarchy or feedback.
- Centralize semantic design tokens in CSS custom properties and map them into the Tailwind theme. Avoid hardcoded design values and duplicated styles; prefer reusable primitives and consistent interaction states.
- Design responsive layouts and prepare token overrides for light and dark themes. Do not select the final palette or typography yet.
- Prioritize readability and contrast over transparency. Use semantic markup, keyboard navigation, and visible focus. Respect reduced-motion preferences and limit blur, animation, and decorative effects for performance; provide opaque surfaces when needed.

## Code quality and validation

- Use the Sonar way quality profile and applicable [SonarSource rules](https://rules.sonarsource.com/) as the baseline: [TypeScript](https://rules.sonarsource.com/typescript/), [JavaScript](https://rules.sonarsource.com/javascript/), [C#](https://rules.sonarsource.com/csharp/), [CSS](https://rules.sonarsource.com/css/), and [HTML](https://rules.sonarsource.com/html/).
- Prioritize maintainability, reliability, security, readability, and simplicity. Use meaningful names, explicit contracts, and clear responsibilities. Use PascalCase for types and public C# members, and camelCase for locals and TypeScript functions. Follow repository formatting conventions.
- Keep cognitive complexity low. Avoid duplicated logic, deep nesting, dead code, and unused imports. Handle errors explicitly; do not fail silently. Apply SOLID, DRY, KISS, and YAGNI without overengineering.
- Resolve applicable static analysis findings in new or modified code. Consult official rule descriptions when in doubt. Never suppress warnings, disable rules, or add exclusions just to pass validation.
- Test business rules and regressions at the appropriate boundary. When changing authorization or persistence, test both permitted access and cross-tenant denial.
- Run relevant builds, tests, and available static analysis for the affected scope before reporting completion. Clearly report checks that could not be run and why; never claim a check passed unless it was executed.

## Git and agent workflow

- Before modifying files, verify the Git root and active branch and inspect the working tree. Resolve paths relative to that root. Never create nested Git repositories or duplicate project directories.
- Preserve unrelated changes. Keep work focused and avoid unnecessary abstractions, dependencies, and premature optimization.
- Prefer existing framework capabilities and project dependencies when they adequately solve the problem. Before adding a dependency, explain why those options are insufficient.
- Use focused branches and Conventional Commits: `type(scope): imperative summary` (for example, `feat(web): add club roster view`).
- Never install global tools, delete important files, commit, or push without explicit approval.
- Validate affected functionality and report changed files, checks and results, assumptions, blockers, and relevant architectural decisions.
