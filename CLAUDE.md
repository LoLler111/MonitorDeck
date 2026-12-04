# MonitorDeck – note per lo sviluppo

## Rilasci e aggiornamento automatico (da rispettare a ogni pubblicazione)

Le app non usano mai l'API REST di GitHub (`api.github.com`) per gli aggiornamenti: senza token permette 60 richieste l'ora per indirizzo IP, in comune fra tutti i dispositivi della stessa rete. Leggono solo link di github.com senza quel limite, e quei link si costruiscono dal **tag** e dai **nomi fissi dei file**: se una release non rispetta le regole qui sotto, le copie installate non la vedono o non riescono a scaricarla. Non reintrodurre l'API (né `GithubSource` di Velopack) per comodità.

Come controlla (`src/Updater.cs`, `FetchLatest`):
- Versione: richiesta HEAD a `https://github.com/LoLler111/MonitorDeck/releases/latest` senza seguire il rimando;
  il tag si legge da dove rimanda (`…/releases/tag/v2.2.0`).
- File: `…/releases/download/<tag>/MonitorDeck.exe` e `…/releases/download/<tag>/MonitorDeck.exe.sha256`
  (l'impronta viene verificata prima di sostituire l'exe).
- Note mostrate all'utente: la sezione `## [X.Y.Z]` di `CHANGELOG.md` **al tag**, letta da
  `raw.githubusercontent.com/LoLler111/MonitorDeck/<tag>/CHANGELOG.md`.

Regole per ogni release (`.github/workflows/release.yml`, avviato dal tag `vX.Y.Z` oppure a mano su main: dalle sessioni
cloud il push dei tag non passa, quindi lì si usa
`gh api -X POST repos/LoLler111/MonitorDeck/actions/workflows/release.yml/dispatches -f ref=main`, che prende la
versione da `AppInfo.Version` e crea il tag su quel commit):
1. Tag `vX.Y.Z` uguale a `AppInfo.Version` (il workflow lo controlla).
2. **Mai pre-release** e mai lasciata in bozza: `releases/latest` considera solo l'ultima release pubblicata non
   pre-release.
3. Nella release devono esserci, con questi nomi esatti, `MonitorDeck.exe` e `MonitorDeck.exe.sha256`, caricati
   insieme alla creazione (`gh release create <tag> MonitorDeck.exe MonitorDeck.exe.sha256 …`). Non rinominarli.
4. `CHANGELOG.md` deve avere la sezione `## [X.Y.Z]` già nel commit del tag (la usano sia il workflow per le note
   della release sia l'app).
5. Se cambia il repository vanno aggiornati `AppInfo.RepoOwner` / `AppInfo.RepoName`.
