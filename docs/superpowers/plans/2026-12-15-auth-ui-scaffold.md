# Auth UI Minimal Scaffold Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Scaffold lean Angular 20 Auth SPA at `src/iM.SSO.Auth` with mock sign-in → home placeholder; no Aspire, no API.

**Architecture:** `ng new` standalone + routing + SCSS into `src/`; add sign-in and home routes; sessionStorage mock flag; port 4300; README.

**Tech Stack:** Angular 20, Angular CLI, npm, SCSS

## Global Constraints

- Path exactly `src/iM.SSO.Auth`; npm name `im-sso-auth`
- `--skip-git` — no nested `.git`
- Mock only: any non-empty username/password; no API calls
- Do not change AppHost or `iM.SSO.Web` auth
- Port **4300**

---

### Task 1: Scaffold, mock routes, README

**Files:**
- Create: `src/iM.SSO.Auth/**`
- Modify: `README.md`
- Do not modify: `src/iM.SSO.AppHost/**`

- [ ] **Step 1:** `ng new` under `src/` with skip-git; normalize folder to `iM.SSO.Auth`; set package name `im-sso-auth`
- [ ] **Step 2:** Set serve port 4300; add mock auth service + sign-in + home routes; default `/` → `/sign-in`
- [ ] **Step 3:** `npm start` smoke (or build) on 4300
- [ ] **Step 4:** Update README (Auth UI section + layout tree)
- [ ] **Step 5:** Commit Auth app + README only
