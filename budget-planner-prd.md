# Product Requirements Document: CashPilot

## Übersicht

Ein Budget Planner für verschiedene Einkommensmodelle: Angestellte mit Fixgehalt, Angestellte mit Fixgehalt + Boni, und Freelancer mit variablem Einkommen.

**Tech Stack:** .NET 9, Blazor Server, SQLite, Entity Framework Core, Frankfurter API (Währungskurse)

**Deployment:** Hinter Gateway Proxy (HTTP intern)

---

## Authentifizierung

### Register
- Email
- Passwort (mit Bestätigung)
- Nach Registration → Setup Wizard

### Login
- Email + Passwort
- Remember Me Option (verlängert Refresh Token auf 90 Tage)
- JWT Access Token + Refresh Token

### Token Handling
- Access Token: 15 Min
- Refresh Token: 30 Tage (90 mit Remember Me), sliding expiration
- Silent Refresh im Blazor Client automatisch
- User bemerkt kein Re-Auth

### Logout
- Access + Refresh Token invalidieren
- Redirect zu Login

---

## User Setup (Onboarding)

Nach der Registrierung durchläuft der User einen Setup-Wizard:

### Schritt 1: Einkommensmodell
- Auswahl: Fixgehalt | Fixgehalt + Boni | Freelancer

### Schritt 2: Aktueller Kontostand
- **Pflichtfeld:** Aktueller Kontostand zum Stichtag
- Währung (default: EUR)
- Stichtag (default: heute)
- Wird als initiale "Opening Balance" Transaktion gespeichert

### Schritt 3: Standardkategorien
- Vorauswahl der gewünschten Default-Kategorien
- Optional: Eigene hinzufügen

### Schritt 4: Fertig
- Redirect zu Dashboard

---

## Einkommensmodelle

### 1. Fixgehalt (Angestellte)
- Monatliches Gehalt als wiederkehrende Einnahme
- Optionale Angabe von Netto/Brutto

### 2. Fixgehalt + Boni (Angestellte)
- Basis wie Fixgehalt
- Zusätzliche unregelmäßige Boni buchbar

### 3. Freelancer (Variables Einkommen)
- Rechnungen erfassen mit: Rechnungsnummer, Kunde, Betrag, Rechnungsdatum
- Zahlungseingänge pro Rechnung tracken (Teilzahlungen möglich)
- Mehrere Zahlungen pro Rechnung an unterschiedlichen Tagen buchbar
- Status: Offen, Teilbezahlt, Bezahlt, Überfällig

---

## Kernfunktionen

### Transaktionen

**Einnahmen:**
- Typ: Gehalt | Bonus | Rechnungszahlung | Sonstige
- Betrag in beliebiger Währung
- Datum (für Wechselkurs)
- Kategorie
- Notiz (optional)
- Bei Rechnungszahlung: Verknüpfung zur Rechnung

**Ausgaben:**
- Betrag in beliebiger Währung
- Datum (für Wechselkurs)
- Kategorie
- Notiz (optional)
- Wiederkehrend: Ja/Nein (mit Intervall)

### Währungshandling

- Eingabe in jeder unterstützten Währung
- Automatische Kursabfrage via Frankfurter API zum Transaktionsdatum
- Speicherung: Normalisierter EUR-Betrag + Originalbetrag + Originalwährung + Wechselkurs
- Caching der Kurse in DB (API-Aufrufe minimieren)

### Kategorien

**Einnahmen-Kategorien (Beispiele):**
- Gehalt
- Bonus
- Freelance/Projekte
- Zinsen/Dividenden
- Sonstiges

**Ausgaben-Kategorien (Beispiele):**
- Wohnen (Miete, Strom, etc.)
- Lebensmittel
- Transport
- Versicherungen
- Freizeit
- Gesundheit
- Bildung
- Steuern/Abgaben
- Geschäftsausgaben
- Sonstiges

Kategorien sind vom User erweiterbar/anpassbar.

### Rechnungsverwaltung (Freelancer)

| Feld | Typ | Beschreibung |
|------|-----|--------------|
| InvoiceNumber | string | Rechnungsnummer |
| Customer | string | Kundenname |
| Amount | decimal | Rechnungsbetrag (Original) |
| Currency | string | Währung |
| AmountEur | decimal | Normalisiert auf EUR |
| IssueDate | date | Rechnungsdatum |
| DueDate | date | Fälligkeitsdatum |
| Status | enum | Open, PartiallyPaid, Paid, Overdue |
| PaidAmount | decimal | Summe aller Zahlungen (EUR) |

**Zahlungseingänge:**
- Mehrere Zahlungen pro Rechnung möglich
- Jede Zahlung mit eigenem Datum (→ eigener Wechselkurs)
- Automatische Statusaktualisierung

---

## Datenmodell

### User
```
Id (Guid)
Email (string)
PasswordHash (string)
IncomeModel (enum: Fixed, FixedWithBonus, Freelancer)
DefaultCurrency (string, default: EUR)
SetupCompleted (bool)
CreatedAt (datetime)
```

### Category
```
Id (Guid)
UserId (Guid, FK)
Name (string)
Type (enum: Income, Expense)
Icon (string, optional)
Color (string, optional)
IsDefault (bool)
SortOrder (int)
```

### Transaction
```
Id (Guid)
UserId (Guid, FK)
CategoryId (Guid, FK, nullable) - null bei OpeningBalance
Type (enum: Income, Expense, OpeningBalance)
IncomeType (enum: Salary, Bonus, InvoicePayment, Other) - nullable
Amount (decimal) - normalisiert EUR
OriginalAmount (decimal)
OriginalCurrency (string)
ExchangeRate (decimal)
ExchangeRateEstimated (bool) - true wenn Fallback verwendet
TransactionDate (date)
Description (string, optional)
InvoiceId (Guid, FK, nullable) - Verknüpfung bei Rechnungszahlung
IsRecurring (bool)
RecurrenceRule (string, nullable) - z.B. "MONTHLY;DAY=1"
CreatedAt (datetime)
```

### Invoice (nur Freelancer)
```
Id (Guid)
UserId (Guid, FK)
InvoiceNumber (string)
CustomerName (string)
Amount (decimal) - Originalbetrag
Currency (string)
AmountEur (decimal) - normalisiert
ExchangeRate (decimal)
IssueDate (date)
DueDate (date)
Status (enum: Open, PartiallyPaid, Paid, Overdue)
Notes (string, optional)
CreatedAt (datetime)
```

### InvoicePayment
```
Id (Guid)
InvoiceId (Guid, FK)
Amount (decimal) - Originalbetrag
Currency (string)
AmountEur (decimal) - normalisiert
ExchangeRate (decimal)
PaymentDate (date)
TransactionId (Guid, FK) - Verknüpfung zur Transaktion
CreatedAt (datetime)
```

### ExchangeRateCache
```
Id (Guid)
BaseCurrency (string)
TargetCurrency (string)
Rate (decimal)
Date (date)
IsEstimated (bool) - true wenn Fallback
FetchedAt (datetime)
```

### PendingExchangeRateUpdate
```
Id (Guid)
TransactionId (Guid, FK)
BaseCurrency (string)
TargetCurrency (string)
Date (date)
RetryCount (int)
LastRetryAt (datetime, nullable)
CreatedAt (datetime)
```

---

## Features

### Dashboard
- Aktueller Kontostand (Einnahmen - Ausgaben)
- Einnahmen/Ausgaben des aktuellen Monats
- Trend-Graph (letzte 6/12 Monate)
- Offene Rechnungen (Freelancer)
- Top Ausgaben-Kategorien

### Transaktionsliste
- Filterbar nach: Zeitraum, Kategorie, Typ, Währung
- Sortierbar nach: Datum, Betrag
- Suche nach Beschreibung
- Bulk-Aktionen (Löschen, Kategorie ändern)

### Graphische Visualisierung
- Einnahmen vs. Ausgaben (Balkendiagramm, zeitlich)
- Ausgaben nach Kategorie (Tortendiagramm)
- Trend über Zeit (Liniendiagramm)
- Freelancer: Rechnungsstatus-Übersicht

### Reports (PDF)
- Zeitraum wählbar
- Filter nach Kategorien
- Enthält: Zusammenfassung, Detailliste, Grafiken
- Kein Branding/Logo

### CSV Import
- Mapping der Spalten (flexibel)
- Vorschau vor Import
- Duplikaterkennung
- Unterstützte Formate: Datum, Betrag, Währung, Kategorie, Beschreibung

### Wiederkehrende Transaktionen
- Intervalle: Täglich, Wöchentlich, Monatlich, Jährlich
- Automatische Generierung oder Erinnerung
- Bearbeitbar (einzeln oder Serie)

---

## Währungs-API Integration

**Frankfurter API:**
- Endpoint: `https://api.frankfurter.dev/v1/{date}?base={currency}&symbols=EUR`
- Kostenlos, kein API-Key
- Historische Daten ab 1999
- Daten von EZB

**Ablauf:**
1. User gibt Betrag + Währung + Datum ein
2. System prüft Cache für Kurs an diesem Datum
3. Falls nicht vorhanden: API-Abfrage, Ergebnis cachen
4. Berechnung: `AmountEur = OriginalAmount * ExchangeRate`

**Fallback mit Retry:**
1. Bei API-Fehler: Letzten bekannten Kurs verwenden
2. Transaktion mit `ExchangeRateEstimated = true` speichern
3. Eintrag in `PendingExchangeRateUpdate` erstellen
4. Background Job (alle 6h): Pending Updates abarbeiten
   - Bei Erfolg: Transaktion aktualisieren, Flag auf false, Pending löschen
   - Bei Fehler: RetryCount erhöhen, nach 10 Versuchen aufgeben
5. Offline-Modus: Nur EUR-Eingaben oder manuelle Kursangabe

---

## UI/UX Anforderungen

### Navigation
- Dashboard (Home)
- Transaktionen
- Rechnungen (nur Freelancer)
- Kategorien
- Reports
- Einstellungen

### Eingabeformulare
- Währungsauswahl mit Autocomplete
- Datepicker für Transaktionsdatum
- Kategorie-Dropdown mit Farbindikatoren
- Quick-Add für häufige Transaktionen

### Responsive Design
- Desktop-optimiert (primär)
- Tablet-kompatibel
- Mobile: Grundfunktionen

---

## Technische Anforderungen

### Performance
- Transaktionsliste: Pagination (50 pro Seite)
- Lazy Loading für Grafiken
- Wechselkurs-Cache: Min. 24h Gültigkeit

### Sicherheit
- Authentifizierung mit ASP.NET Identity
- Daten pro User isoliert
- HTTP (hinter Gateway Proxy mit TLS-Termination)

### Datenbank
- **Zentrale DB (Identity):** User-Credentials, RefreshTokens
- **User DB (pro User):** `data/{userId}.db` - alle Finanzdaten
- Entity Framework Core
- Migrations für beide DB-Typen

### Backup/Export
- Vollständiger Datenbank-Export (SQLite file download)
- JSON-Export aller User-Daten
- Für SaaS-Compliance und Datenmitnahme

---

## UI Theme

- **Dark Mode only**
- Moderne, cleane Optik
- Konsistente Farbpalette für Kategorien

---

## Architektur-Entscheidungen

### Multi-Tenancy
- **Eine SQLite DB pro User**
- DB-File: `data/{userId}.db`
- Vorteile: Isolation, einfaches Backup/Export, keine Row-Level-Security nötig
- Zentrale DB nur für User-Credentials (Identity)

### Background Jobs
- `IHostedService` für Exchange Rate Retry (alle 6h)
- Iteriert über alle User-DBs, prüft `PendingExchangeRateUpdate`

### Authentifizierung
- ASP.NET Identity mit Refresh Tokens
- Access Token: 15 Min Gültigkeit
- Refresh Token: 30 Tage Gültigkeit, sliding expiration
- Silent Refresh im Frontend → User merkt nichts
- "Remember Me" verlängert Refresh Token auf 90 Tage
