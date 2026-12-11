# Monitor Deck

Piccola app per Windows che comanda i monitor via **DDC/CI**: cambio ingresso, luminosità, volume e tutti gli altri comandi che il monitor mette a disposizione, senza usare i tasti dietro lo schermo.

**Sito:** [loller111.github.io/MonitorDeck](https://loller111.github.io/MonitorDeck/)

<p align="center">
  <img src="docs/finestra.png" alt="Finestra compatta" height="380">
  &nbsp;
  <img src="docs/finestra-espansa.png" alt="Finestra con tutti i controlli" height="380">
</p>

## Funzioni

- **Finestra compatta** con i comandi principali: ingresso, luminosità, contrasto e volume (con muto).
- **Pulsante di accensione** accanto al nome del monitor: spegne e riaccende il monitor selezionato, con il tipo di spegnimento che preferisci.
- **Tutti i monitor collegati**, uno alla volta: frecce, clic sul nome o `Ctrl+Tab`.
- **Tutti i controlli**: un pulsante allarga la finestra e mostra ogni comando supportato dal monitor (modalità immagine, profili colore, RGB, nitidezza, lingua del menu, alimentazione, ripristini, firmware…).
- **Ancorata al bordo dello schermo**: una linguetta semitrasparente su un lato del monitor; passandoci sopra col cursore esce la finestra, che rientra quando ti sposti. La linguetta si trascina lungo tutta la cornice di qualsiasi monitor.
- **Icona nell'area di notifica**: clic per aprire o chiudere la finestra, tasto destro per il menu rapido.
- **Scorciatoie globali** configurabili, con indicatore a schermo.
- **Aggiornamenti automatici** dalle release di GitHub, con le novità di ogni versione.
- Un solo file `.exe` di circa 120 KB, senza installazione: usa il .NET Framework già presente in Windows 10 e 11.

## Installazione

1. Scarica `MonitorDeck.exe` dall'[ultima release](https://github.com/LoLler111/MonitorDeck/releases/latest).
2. Mettilo in una cartella dove hai i permessi di scrittura (es. `Documenti\MonitorDeck`): lì l'app salva `MonitorDeck.ini` e si aggiorna da sola.
3. Avvialo. Per farlo partire con Windows: menu `⋯` → **Avvia con Windows** (parte ridotto nell'area di notifica).

Sul monitor deve essere attivo **DDC/CI** (di solito nel menu del monitor, sotto "Altro" o "Sistema").

## Uso

| Dove | Cosa fa |
|---|---|
| Frecce ‹ › sulla scheda del monitor | Passa al monitor precedente o successivo (e lo evidenzia a schermo) |
| Clic sul nome del monitor | Elenco di tutti i monitor e **Rinomina** del monitor selezionato |
| Tasto destro su un ingresso | Rinomina o nascondi l'ingresso |
| Pulsante di accensione ⏻ | Spegne o riaccende il monitor selezionato |
| Tasto destro (o freccetta) sul pulsante di accensione | Sceglie il tipo di spegnimento |
| **Tutti i controlli** | Allarga o riduce la finestra |
| Icona puntina | Sempre in primo piano |
| `⋯` | Menu: avvio con Windows, aggiornamenti, impostazioni, informazioni |
| `X` | Nasconde nell'area di notifica (disattivabile dal menu) |
| `F5` | Rilegge i valori dal monitor |
| Rotellina sugli slider | Regolazione fine |

La finestra si riapre nella posizione dove l'avevi lasciata, anche sul secondo schermo.

### Linguetta sul bordo dello schermo

Dal menu `⋯` (o dall'icona nell'area di notifica) scegli **Ancora al bordo dello schermo**: la finestra si nasconde e su un lato del monitor resta una piccola linguetta semitrasparente.

| Sulla linguetta | Cosa fa |
|---|---|
| Passaci sopra col cursore | Esce la finestra, senza togliere il fuoco all'app che stai usando |
| Clic | Apre la finestra e la rende attiva |
| Trascinala | Si sposta lungo il bordo più vicino al cursore: sinistra, destra, alto o basso, su qualsiasi monitor |
| Tasto destro | Menu dell'app (da qui la togli dal bordo) |

La finestra rientra da sola quando il cursore lascia finestra e linguetta, ma non mentre usi un menu o trascini una leva; rientra anche con `Esc` o con il pulsante "riduci". Se l'hai aperta con l'icona o con una scorciatoia resta aperta finché non la usi o non clicchi altrove. Con un gioco o un video a schermo intero su quel monitor la linguetta si nasconde. Posizione e lato restano salvati in `MonitorDeck.ini` (`Ancorata`, `AncoraSchermo`, `AncoraLato`, `AncoraPosizione`).

### Scorciatoie predefinite

| Tasti | Azione |
|---|---|
| `Ctrl+Alt+1` / `2` / `3` | DisplayPort / HDMI 1 / HDMI 2 |
| `Ctrl+Alt+↑` / `↓` | Luminosità +10 / −10 |
| `Ctrl+Alt+0` | Luminosità 0 |
| `Ctrl+Alt+M` | Apri o chiudi la finestra |

Si cambiano in `MonitorDeck.ini`, sezione `[Scorciatoie]`. Azioni disponibili: `ingresso:HDMI 2` (nome come nella finestra), `ingresso:15` (valore VCP), `ingresso:successivo`, `luminosita:+10`, `luminosita:30`, `contrasto:+5`, `volume:+5`, `muto`, `profilo:5`, `monitor:successivo`, `monitor:precedente`, `monitor:2`, `alimentazione` (spegne o riaccende), `alimentazione:spegni`, `alimentazione:accendi`, `finestra`. Le scorciatoie agiscono sul monitor selezionato nella finestra.

### Accensione e spegnimento

Il pulsante rosso accanto al nome del monitor ne mostra lo stato: simbolo acceso quando il monitor è acceso, scuro quando è spento o in standby, lampeggiante mentre il comando è in corso, grigio se il monitor non dice in che stato è. Un clic lo spegne; da spento, un clic lo riaccende.

Con il **tasto destro** (o la freccetta in basso a destra) scegli il tipo di spegnimento, che resta salvato per quel monitor. Il menu mostra solo i tipi che il monitor dichiara:

| Tipo | Cosa succede |
|---|---|
| Standby / Sospensione | Il monitor resta pronto: di solito si riaccende anche dall'app |
| Spento (risparmio) | Schermo spento a basso consumo: di solito si riaccende anche dall'app (predefinito) |
| Spento | Spegnimento completo: spesso serve il tasto del monitor per riaccenderlo (chiede conferma) |
| Tutti gli schermi (Windows) | Spegne tutti gli schermi come fa Windows: si riaccendono muovendo il mouse o premendo un tasto |

Da spento, molti monitor non rispondono più ai comandi DDC/CI: se il pulsante non lo riaccende, usa il tasto di accensione del monitor. Il comando è anche nel menu dell'icona nell'area di notifica, comodo quando la finestra è proprio sul monitor spento.

### Ingressi

Alcuni monitor danno alle porte il nome sbagliato (per esempio certi LG chiamano "DVI" l'ingresso HDMI). Fai **tasto destro sull'ingresso → Rinomina** e scrivi il nome che preferisci, anche "PS5" o "Portatile". Il nome vale solo per quel monitor; lasciandolo vuoto, o con "Torna al nome originale", si ripristina quello di partenza. Le scorciatoie scritte con il nome originale (`ingresso:DVI`) continuano a funzionare.

Allo stesso modo puoi dare un nome a ogni monitor: clic sul nome del monitor → **Rinomina**. Con due monitor dello stesso modello ognuno ha il suo nome.

Se il monitor elenca porte che non ha (succede con alcuni LG), fai **tasto destro sull'ingresso → Nascondi**. Per farle ricomparire: tasto destro su un ingresso → **Mostra tutti gli ingressi**.

I nomi scelti nella finestra finiscono nelle sezioni `[NomiIngressi]` e `[NomiMonitor]` del file `.ini`.

Gli ingressi vengono letti dal monitor e numerati per tipo (DisplayPort, HDMI 1, HDMI 2…), anche quando il produttore usa codici fuori standard. Se il tuo monitor non li comunica, usa la sezione `[Ingressi]` del file `.ini` (`Nome=valore`). Per un solo monitor crea una sezione con il suo nome:

```ini
[Ingressi AW3423DWF]
PC=15
Console=17
Portatile=19
```

### Codici del produttore

I codici VCP da E0 a FF sono riservati ai produttori, che non ne pubblicano il significato (Dell lo dichiara esplicitamente). Per questo sono nascosti: si mostrano con il pulsante in fondo a "Tutti i controlli". Cambiali con cautela, perché su alcuni monitor spengono lo schermo. Se scopri cosa fa un codice, puoi dargli un nome:

```ini
[Nomi AW3423DWF]
E0=Livello ombre
```

## Note

- In modalità HDR molti monitor bloccano la luminosità: non è un limite dell'app.
- Le app del produttore (Alienware, Dell Display Manager…) possono restare aperte. Se però applicano profili automatici per applicazione, reimposteranno la luminosità quando cambi finestra.
- Alcuni monitor, una volta spenti via DDC/CI, si riaccendono solo con il tasto: per questo il pulsante usa di base "Spento (risparmio)" e chiede conferma prima dello spegnimento completo.
- Molti LG (per esempio gli UltraGear) ignorano il comando standard per cambiare ingresso. Con una scheda NVIDIA l'app invia anche il comando LG dedicato. Una volta passato a un altro ingresso, il monitor non riceve più comandi dal PC: per tornare usa il tasto del monitor.

## Compilare

Non serve installare niente: doppio clic su `build.bat`. Usa il compilatore C# incluso in Windows (.NET Framework 4.x) e crea `MonitorDeck.exe`.

Per provare l'interfaccia senza un monitor DDC/CI (per esempio in una macchina virtuale): `MonitorDeck.exe --demo` simula due monitor.

## Pubblicare una nuova versione

1. Scrivi le novità in [CHANGELOG.md](CHANGELOG.md) sotto `## [Non rilasciato]`.
2. Esegui `.\release.ps1 2.1.0` (con il numero della nuova versione).

Lo script aggiorna versione e changelog, fa il commit, crea il tag e lo invia. GitHub Actions compila l'exe e pubblica la release con le note del changelog. Da quel momento le app installate propongono l'aggiornamento.

## Licenza

[MIT](LICENSE)
