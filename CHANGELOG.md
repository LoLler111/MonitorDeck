# Changelog

Tutte le modifiche importanti a Monitor Deck sono elencate qui.
Il formato segue [Keep a Changelog](https://keepachangelog.com/it-IT/1.1.0/) e le versioni seguono il [Semantic Versioning](https://semver.org/lang/it/).

Ogni release pubblicata su GitHub usa come note la sezione della sua versione: è anche il testo che l'app mostra quando propone un aggiornamento.

## [Non rilasciato]

## [2.3.0] - 2026-12-11

### Aggiunto
- **Linguetta sul bordo dello schermo**: menu → "Ancora al bordo dello schermo". La finestra si nasconde e su un lato del monitor resta una linguetta semitrasparente: passandoci sopra col cursore la finestra esce accanto alla linguetta (senza togliere il fuoco all'app che stai usando) e rientra quando il cursore se ne va. Un clic la apre e la rende attiva, il tasto destro apre il menu.
- La linguetta si **trascina lungo tutta la cornice** di qualsiasi monitor: si attacca al bordo più vicino al cursore (sinistra, destra, alto o basso) e la posizione resta salvata. Con un gioco o un video a schermo intero su quel monitor si nasconde.

## [2.2.1] - 2026-12-04

### Corretto
- **Controllo aggiornamenti senza il limite di GitHub**: l'app non interroga più l'API di GitHub, che senza account permette 60 richieste l'ora per rete (con più PC sulla stessa rete il controllo poteva fallire). Ora legge il rimando della pagina dell'ultima release e le note da questo CHANGELOG, che non hanno quel limite.

## [2.2.0] - 2026-11-22

### Aggiunto
- **Pulsante di accensione** accanto al nome del monitor: un clic spegne il monitor selezionato, un altro lo riaccende. Il simbolo rosso cambia con lo stato: acceso, spento o in standby, comando in corso. Da spento, al posto dei controlli la finestra spiega come riaccenderlo.
- **Tipo di spegnimento**: tasto destro (o la freccetta) sul pulsante di accensione → Standby, Sospensione, Spento (risparmio), Spento, oppure "Tutti gli schermi" come fa Windows. Il menu mostra solo i tipi che il monitor supporta e la scelta resta salvata per quel monitor. Solo lo spegnimento completo chiede conferma, perché spesso serve il tasto del monitor per riaccenderlo.
- Accendi/spegni anche dal menu dell'icona nell'area di notifica e con le scorciatoie `alimentazione`, `alimentazione:spegni` e `alimentazione:accendi`.

## [2.1.1] - 2026-11-10

### Corretto
- **"Il monitor non risponde" con monitor che supportano DDC/CI**: Windows può assegnare al monitor l'handle 0, che è valido, ma l'app lo scartava senza nemmeno inviare il comando. Succedeva soprattutto quando Monitor Deck è l'unico programma che parla col monitor (per esempio con un solo LG UltraGear in DisplayPort): ingressi, luminosità e "Tutti i controlli" restavano vuoti.
- **Cambio ingresso sui monitor LG**: molti LG (per esempio gli UltraGear) accettano il comando standard ma restano sull'ingresso attuale. Con una scheda NVIDIA l'app ora invia anche il comando LG dedicato, e il cambio funziona. Per tornare al PC, però, serve il tasto del monitor: sull'ingresso non attivo questi monitor non ricevono comandi.

## [2.1.0] - 2026-11-10

### Aggiunto
- **Rinominare gli ingressi**: tasto destro sul pulsante → "Rinomina". Utile quando il monitor dà alla porta il nome sbagliato, come certi LG che chiamano "DVI" l'ingresso HDMI, o per scrivere direttamente "PS5" o "Portatile". Il nome vale per quel monitor, resta salvato e compare anche nel menu dell'area di notifica; "Torna al nome originale" lo annulla. Le scorciatoie con il nome originale continuano a funzionare.
- **Rinominare i monitor**: clic sul nome del monitor → "Rinomina". Il nuovo nome compare nella finestra, nell'elenco dei monitor e nell'indicatore a schermo. Due monitor dello stesso modello possono avere nomi diversi.

## [2.0.2] - 2026-11-06

### Aggiunto
- **Contrasto nella pagina principale**, sotto la luminosità.
- **Nascondere gli ingressi che il monitor non ha**: tasto destro sul pulsante → "Nascondi". Alcuni monitor, per esempio diversi LG, dichiarano anche porte che non esistono. La scelta vale per quel monitor e resta salvata; "Mostra tutti gli ingressi" (sempre col tasto destro) li riporta. Accanto a "Ingresso" si vede quanti sono nascosti.

### Corretto
- **Regolazioni perse trascinando le leve**: a volte la leva restava, per esempio, a 0 mentre il monitor no. Ora tra un comando DDC/CI e il successivo c'è sempre la pausa minima richiesta dallo standard. Inoltre, quando smetti di trascinare, l'app rilegge il valore dal monitor e, se non coincide, lo rimanda (fino a tre volte). Se il monitor continua a rifiutarlo, la leva si sposta sul valore reale e compare un avviso.
- Il tasto destro sui pulsanti non attiva più il comando del pulsante.

## [2.0.1] - 2026-11-05

### Corretto
- Gli ingressi con codici fuori standard non compaiono più come "Ingresso 19": le porte vengono numerate per tipo. Ad esempio, su Alienware AW3423DWF il codice 0x13 diventa "HDMI 2"; una porta sola resta "HDMI" o "VGA".
- Ingressi in ordine: DisplayPort, poi HDMI 1, HDMI 2…

### Modificato
- I codici del produttore (E0–FF) sono nascosti: i produttori non ne pubblicano il significato e su alcuni monitor spengono lo schermo. Si mostrano con il pulsante in fondo a "Tutti i controlli" o dal menu, insieme a un avviso.
- Le scorciatoie per l'ingresso accettano il nome (`ingresso:HDMI 2`) e `ingresso:successivo`. Le scorciatoie predefinite create dalla 2.0.0 vengono convertite da sole.
- Il file `.ini` nuovo non impone più nomi di ingressi e profili: arrivano dal monitor.

### Aggiunto
- Sezione `[Nomi]` (o `[Nomi NomeMonitor]`) nel file `.ini` per dare un nome a qualsiasi comando, utile per i codici del produttore.

## [2.0.0] - 2026-11-05

### Aggiunto
- **Finestra principale** compatta, oltre all'icona nell'area di notifica: si trascina dall'intestazione, si riapre dove l'avevi lasciata (anche allargata o compatta), si riduce a icona e può restare sempre in primo piano.
- **Tutti i monitor collegati**, uno alla volta: si cambia con le frecce, cliccando sul nome o con Ctrl+Tab. Il monitor scelto viene evidenziato a schermo.
- Nomi reali dei monitor (come in Impostazioni di Windows), risoluzione e monitor principale.
- **Comandi principali** in vista: ingresso, luminosità e volume, con pulsante per disattivare l'audio.
- **Tutti i controlli**: un pulsante allarga la finestra e mostra tutto quello che il monitor supporta (contrasto, modalità immagine, profili colore, guadagni e livelli del nero RGB, nitidezza, lingua del menu, alimentazione, ripristini, firmware, codici del produttore…), letto dalla stringa delle capacità DDC/CI.
- Ingressi letti direttamente dal monitor, con nomi personalizzabili anche per singolo monitor (`[Ingressi NomeMonitor]` nel file `.ini`).
- **Aggiornamenti automatici** dalle release GitHub: avviso nella finestra e nell'area di notifica, note della versione, download con verifica SHA-256 e riavvio automatico.
- Nuove scorciatoie: `volume:+5`, `muto`, `monitor:successivo`, `monitor:2`, `finestra`.
- Conferma prima dei comandi irreversibili (ripristino di fabbrica, spegnimento del monitor).
- Rilevamento automatico quando colleghi o scolleghi un monitor.
- Menu scuri coerenti con lo stile dell'app.
- Un secondo avvio dell'exe riporta in primo piano la finestra già aperta.

### Modificato
- Il clic sull'icona nell'area di notifica apre e chiude la finestra (prima apriva un pannello a comparsa).
- Il pulsante di chiusura nasconde l'app nell'area di notifica (disattivabile dal menu).
- "Avvia con Windows" ora parte ridotta nell'area di notifica.
- Il codice è diviso in più file nella cartella `src/`.

### Rimosso
- La modalità "finestra fissa": ora la finestra principale fa lo stesso lavoro.

## [1.0.0] - 2026-11-05

### Aggiunto
- Prima versione: pannello nell'area di notifica con ingresso, luminosità, contrasto e profili colore via DDC/CI.
- Scorciatoie globali configurabili e indicatore a schermo.
- Impostazioni in `MonitorDeck.ini` e avvio con Windows.

[Non rilasciato]: https://github.com/LoLler111/MonitorDeck/compare/v2.2.1...HEAD
[2.2.1]: https://github.com/LoLler111/MonitorDeck/compare/v2.2.0...v2.2.1
[2.2.0]: https://github.com/LoLler111/MonitorDeck/compare/v2.1.1...v2.2.0
[2.1.1]: https://github.com/LoLler111/MonitorDeck/compare/v2.1.0...v2.1.1
[2.1.0]: https://github.com/LoLler111/MonitorDeck/compare/v2.0.2...v2.1.0
[2.0.2]: https://github.com/LoLler111/MonitorDeck/compare/v2.0.1...v2.0.2
[2.0.1]: https://github.com/LoLler111/MonitorDeck/compare/v2.0.0...v2.0.1
[2.0.0]: https://github.com/LoLler111/MonitorDeck/compare/v1.0.0...v2.0.0
[1.0.0]: https://github.com/LoLler111/MonitorDeck/releases/tag/v1.0.0
