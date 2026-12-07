# Coding Standards (Review Checklist)

Reviewed during `/code-review`. Keep mechanical rules in linters/tests; reserve this file for cross-file judgement calls.

## Blazor Web App (Admin.Blazor)

- **Dual-mode authorization & fallback**: Every create/update/import page must enforce its fine-grained `ExamPermissions.*` policy at both route level (`@attribute [Authorize(Policy = ...)]`) and `OnInitializedAsync`. When unauthorized, suppress form rendering and redirect to `/Account/AccessDenied` before loading auxiliary data.
- **Auxiliary dropdown permission guards**: Guard cross-service lookup calls in `OnInitializedAsync` (e.g., `QuestionBankAppService`, `KnowledgePointAppService`, `PaperAppService`) with the corresponding `Default` permission check so users holding only a single module permission do not hit 403 on page load.
- **Domain constants over magic values**: Use domain enum/smart-enum values (e.g., `PaperType.Fixed.Value`, `PaperType.Random.Value`) rather than raw integer literals.

## Playwright E2E Tests (`SuperAbp.Exam.Admin.Blazor.E2E.Tests`)

- **Shared-database order independence**: All E2E tests share `ExamAdminBlazorE2ECollection`. Never assume seeded records remain on page 1 or that shared banks/knowledge points have fixed counts—seed isolated test entities with unique prefixes and filter/search before asserting or selecting.
- **User-visible semantic locators only**: Target ARIA roles, labels, headings, and visible text. Avoid coupling locators to MudBlazor internal CSS classes (e.g., `.mud-popover-open`).
