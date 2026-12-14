# Queryable PrimeNG Filters Implementation Plan

> **For agentic workers:** Execute task-by-task. Steps use checkbox syntax.

**Goal:** Add PrimeNG-style `Filters` dictionary + `ApplyFilters` to slim queryable helpers.

**Architecture:** `FilterMetadata` + `QueryRequest.Filters`; expression builder ANDs matchMode predicates; skip bad rules; wire filter→sort→Select→page.

**Tech Stack:** .NET 10, EF Core IQueryable expressions, xUnit

**Spec:** `docs/superpowers/specs/2026-12-14-queryable-filters-design.md`

## Task 1: Models
- [ ] Add `FilterMetadata.cs`; extend `QueryRequest` with `Filters`

## Task 2: ApplyFilters + tests
- [ ] Implement `ApplyFilters` / matchMode mapping
- [ ] Tests: contains, equals bool, ignore unknown field/mode
- [ ] Update `ToPagedResultAsync` overload to ApplyFilters before sort
- [ ] README + mark design approved + `graphify update .`
