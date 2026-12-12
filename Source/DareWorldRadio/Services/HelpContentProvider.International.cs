// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

namespace DareWorldRadio.Services;

public static partial class HelpContentProvider
{
    private static List<HelpTopicItem> BuildSpanishSections(string shortcutBlock) =>
    [
        new()
        {
            Id = "overview",
            Title = "1. Introducción a Dare World Radio",
            Content = $"""
Dare World Radio {LicenseContentProvider.AppVersion} es un reproductor gratuito y sin anuncios de radio por internet para Windows, creado por Darko Tadić para escuchar emisoras de todo el mundo con rapidez y comodidad.

La aplicación está disponible en 17 idiomas de interfaz y ofrece soporte completo para uso con teclado, ratón y lectores de pantalla NVDA, JAWS y Narrador de Windows.

Estructura principal de la ventana:
• Barra lateral izquierda: acceso directo a las 18 pestañas de navegación del programa.
• Barra superior: botón Atrás, Comandos de voz, Emisora aleatoria, Actualizar base de datos y cuadro de búsqueda siempre disponible.
• Área central: listas de continentes, países, ciudades, géneros, categorías, emisoras, grabaciones o historial.
• Barra inferior del reproductor: información de la emisora activa, canción y artista en directo, estado de conexión, temporizador, controles de reproducción, grabación, favoritos y volumen.

Pulse F6 en cualquier momento para mover el foco rápidamente entre las zonas principales (Navegación → Búsqueda → Listas → Reproductor).
"""
        },
        new()
        {
            Id = "navigation",
            Title = "2. Navegación y las 18 pestañas principales",
            Content = """
La barra de navegación izquierda contiene 18 secciones organizadas en orden fijo:
1. Inicio: estadísticas generales y listas rápidas (Populares, Reproducidas recientemente y Favoritas).
2. Todas las emisoras: catálogo completo con filtros combinados y paginación.
3. Países: directorio de países con el número de emisoras disponibles.
4. Continentes: exploración jerárquica por continente y país.
5. Ciudades: exploración directa de emisoras por ciudad.
6. Géneros musicales: filtrado rápido por estilo musical.
7. Idiomas: emisoras agrupadas por idioma de emisión.
8. Categorías: clasificación por Nacionales, Locales, Noticias, Música, Deportes y Entretenimiento.
9. Populares: las emisoras más escuchadas con filtros completos.
10. Favoritas: sus emisoras guardadas con categorías personalizadas y orden manual.
11. Reproducidas recientemente: acceso inmediato a las últimas emisoras escuchadas.
12. Mis emisoras: sus propios enlaces de transmisión añadidos manualmente.
13. Grabaciones: gestión y reproducción de sus grabaciones guardadas.
14. Historial: registro cronológico de reproducción.
15. Configuración: acceso a las 10 pestañas de ajustes del programa.
16. Apoyar el desarrollo: información para apoyar el proyecto.
17. Acerca de: versión actual, autor y comprobación de actualizaciones.
18. Licencia: términos de licencia y avisos legales.

Al iniciar el programa, el foco del teclado se coloca automáticamente en la primera pestaña (Inicio) para que pueda desplazarse de inmediato con las flechas Arriba y Abajo. Además, el programa recuerda localmente la posición del cursor en las listas para que, al regresar a una sección, continúe exactamente donde lo dejó.
"""
        },
        new()
        {
            Id = "search",
            Title = "3. Búsqueda y filtrado de emisoras",
            Content = """
El cuadro de búsqueda en la parte superior está accesible desde cualquier sección.

Cómo buscar:
1. Pulse Ctrl+F (o haga clic en el cuadro de búsqueda) para enfocar la búsqueda.
2. Elija el ámbito de búsqueda en el desplegable izquierdo: Todo (nombre, país, género), Nombre de la emisora, País, Ciudad o Género.
3. Escriba el término deseado y pulse Intro o el botón Buscar. La búsqueda admite alfabeto latino, cirílico y coincidencia sin tildes ni diacríticos. El foco pasa automáticamente a los resultados y el lector de pantalla anuncia el número de emisoras encontradas.

Filtros avanzados (en Todas las emisoras y Populares):
• Filtros múltiples combinables por Continente, País, Ciudad, Género, Idioma y Categoría.
• Casilla «Solo emisoras activas» para mostrar únicamente transmisiones en funcionamiento.
• Ordenación por popularidad, nombre, número de oyentes o incorporaciones recientes.
• Paginación configurable (100, 250, 500 o 1000 emisoras por página) con botones Página anterior y Página siguiente.
• Botón Limpiar filtros para restablecer la búsqueda y todos los filtros activos.
"""
        },
        new()
        {
            Id = "geography",
            Title = "4. Selección por continente, país y ciudad",
            Content = """
Las emisoras se descargan desde Radio Browser API y se almacenan en caché en una base de datos SQLite local para ofrecer una carga instantánea y navegación fluida incluso con grandes listados.

Navegación geográfica:
• Continentes: seleccione un continente (Europa, Asia, África, América del Norte, América del Sur, Oceanía), elija después un país y finalmente la emisora.
• Países: seleccione cualquier país de la lista para abrir directamente sus emisoras.
• Ciudades: explore emisoras filtradas por localidad.

Con el teclado, utilice las flechas Arriba/Abajo para recorrer la lista, Intro o Flecha derecha para entrar en el nivel siguiente, y Retroceso, Flecha izquierda o Alt+Izquierda para volver atrás conservando su posición.
"""
        },
        new()
        {
            Id = "playback",
            Title = "5. Reproducción, grabación y comandos de voz",
            Content = """
La reproducción funciona mediante el motor integrado LibVLC, compatible directamente con transmisiones MP3, AAC, AAC+, OGG, OPUS, FLAC, WAV, M3U, PLS y HLS sin instalar códecs externos.

Controles de reproducción:
• Iniciar reproducción: seleccione una emisora y pulse Intro, haga doble clic o active el botón Reproducir.
• Pausar / Reanudar: botón del reproductor o Ctrl+P.
• Detener: botón Detener o Ctrl+S.
• Emisora siguiente / anterior: botones del reproductor o Ctrl+Derecha / Ctrl+Izquierda.
• Emisora aleatoria: botón Emisora aleatoria en la barra superior o Ctrl+L.
• Volumen: Ctrl+Arriba (+5%), Ctrl+Abajo (-5%), Ctrl+M (Silenciar) o el deslizador del reproductor.
• Copiar URL de la transmisión: barra de herramientas, menú contextual (Shift+F10) o Ctrl+Shift+C.

Grabación de emisiones:
• Inicie o detenga la grabación con Ctrl+Shift+R o desde el reproductor. Compatible con MP3 (128, 192 o 320 kbps) y AVI cuando la señal incluye vídeo. Gestione sus archivos en la pestaña Grabaciones (Ctrl+E).

Comandos de voz:
• Abra el panel de Comandos de voz desde la barra superior o con Ctrl+Shift+V. Por privacidad, el micrófono permanece desactivado por defecto y solo escucha cuando usted lo activa.
"""
        },
        new()
        {
            Id = "favorites",
            Title = "6. Emisoras favoritas y Mis emisoras",
            Content = """
Emisoras favoritas:
• Pulse Ctrl+D o el botón Añadir/Quitar de favoritas para guardar la emisora seleccionada o en reproducción.
• Organice sus favoritas en categorías personalizadas (Crear, Renombrar, Eliminar y Mover a categoría).
• Reordene las emisoras a su gusto con los botones Subir y Bajar.

Mis emisoras:
• Añada, edite y elimine manualmente sus propias URL de radio de forma independiente a la base pública.
• Utilice el botón Probar transmisión (Test Stream) para comprobar al instante si el enlace responde correctamente.
• Tanto sus favoritas como Mis emisoras se conservan siempre intactas al actualizar la base de datos o instalar nuevas versiones del programa.
"""
        },
        new()
        {
            Id = "mouse",
            Title = "7. Uso del programa con el ratón",
            Content = """
Aunque Dare World Radio ofrece control total por teclado, todas sus funciones pueden utilizarse cómodamente con el ratón:

• Pestañas de navegación: haga clic en cualquiera de las 18 secciones de la barra lateral izquierda.
• Selección simple: haga un clic sobre una emisora, país o grabación para seleccionarla sin iniciar la reproducción.
• Doble clic: haga doble clic en una emisora para reproducirla inmediatamente, o en un continente, país o ciudad para abrir su contenido.
• Menú contextual (clic derecho): haga clic derecho sobre cualquier emisora para reproducirla, añadirla a favoritas, copiar su URL o comprobar la transmisión.
• Botones y controles deslizantes: use los botones de la barra superior y del reproductor inferior, y arrastre o haga clic en el deslizador de volumen para ajustarlo con precisión.
• Configuración: haga clic en cualquiera de las 10 pestañas, marque casillas, elija opciones en desplegables y pulse Guardar cambios o Restaurar valores predeterminados.
"""
        },
        new()
        {
            Id = "settings",
            Title = "8. Configuración del programa (las 10 pestañas)",
            Content = """
La sección Configuración dispone de 10 pestañas en orden estricto (navegables con clic o con Flecha izquierda/derecha sin saltos):
1. General: inicio con Windows, inicio minimizado, posición de ventana e idioma de la interfaz.
2. Reproducción: volumen predeterminado, conexión automática, reconexión automática, flujo alternativo, metadatos de canciones y comportamiento al cerrar.
3. Base de datos de radio: actualización automática, solo emisoras activas, actualización manual, cargar nuevas emisoras, limpieza de duplicados y caché.
4. Apariencia: temas visuales (Claro, Oscuro, Azul, Verde y Alto contraste), tamaño de fuente y modo de alto contraste.
5. Accesibilidad: anuncios en vivo para NVDA/JAWS (reproducción, canción, notificaciones) e idioma de comandos de voz.
6. Privacidad: activar o desactivar el historial de escucha, borrar historial y limpiar datos locales.
7. Grabación: carpeta de destino, formato (MP3/AVI) y tasa de bits MP3.
8. Actualizaciones: comprobación al iniciar, versión actual, instalador automático y descarga manual.
9. Ayuda: guía completa accesible y exportación del manual en TXT y PDF.
10. Atajos de teclado: consulta, personalización, detección de conflictos y restablecimiento.

El botón Guardar cambios guarda todos los ajustes y cierra automáticamente la ventana de Configuración para volver al reproductor. El botón Restaurar valores predeterminados devuelve la configuración a su estado original de fábrica.
"""
        },
        new()
        {
            Id = "languages",
            Title = "9. Cambio de idioma de la aplicación",
            Content = """
Dare World Radio admite 17 idiomas de interfaz:
Serbio (latino y cirílico), inglés, alemán, francés, español, italiano, ruso, croata, bosnio, esloveno, macedonio, chino simplificado, árabe (con diseño completo de derecha a izquierda RTL), japonés, portugués, polaco y turco.

• Detección automática durante la instalación: el instalador detecta automáticamente el idioma del sistema operativo Windows para configurar la interfaz inicial adecuada.
• Cambio instantáneo: abra Configuración → General, elija el idioma deseado en la lista desplegable y aplique los cambios. La interfaz, las etiquetas de accesibilidad y la ayuda se actualizan inmediatamente sin perder sus emisoras ni ajustes.
"""
        },
        new()
        {
            Id = "shortcuts",
            Title = "10. Atajos de teclado",
            Content = $"""
Atajos activos actualmente:

{shortcutBlock}

Teclas esenciales de navegación:
• F6: cambiar el foco entre los paneles principales (Navegación → Búsqueda → Listas → Reproductor).
• Intro: reproducir la emisora seleccionada o abrir el elemento actual.
• Retroceso / Alt+Izquierda: volver a la vista o nivel anterior.
• Escape: cerrar diálogos, menús o paneles abiertos.
• Shift+F10 o tecla Menú: abrir el menú contextual del elemento seleccionado.

Puede personalizar cualquier atajo en Configuración → pestaña 10 (Atajos de teclado). El programa detecta conflictos automáticamente, guarda los cambios válidos al instante y permite restablecer un atajo individual o todos los predeterminados.
"""
        },
        new()
        {
            Id = "updates",
            Title = "11. Comprobación y actualizaciones automáticas",
            Content = """
Puede comprobar nuevas versiones en Configuración → Actualizaciones, en la pestaña Acerca de o pulsando Ctrl+U.

Cómo funciona el sistema de actualización automática:
• Compatibilidad total con actualizaciones menores y nuevas versiones principales.
• Verificación criptográfica SHA-256 del paquete descargado antes de iniciar cualquier instalación.
• Instalación automática sin asistente: sin ventanas de selección de idioma, licencias ni botones «Siguiente».
• Cierre y reinicio automáticos: el programa se cierra por sí solo, instala la nueva versión y se vuelve a abrir automáticamente.
• Diálogo de confirmación posterior a la actualización: al reiniciarse, muestra un aviso confirmando que la actualización se ha completado con éxito.
• Limpieza automática: elimina automáticamente los archivos instaladores antiguos descargados previamente.
• Reversión automática segura: si se produce algún error durante la actualización, el sistema restaura la versión anterior conservando siempre intactos sus datos de usuario (favoritas, Mis emisoras, configuración, atajos, grabaciones e historial).
"""
        },
        new()
        {
            Id = "accessibility",
            Title = "12. Accesibilidad (NVDA / JAWS) y contacto",
            Content = $"""
Dare World Radio ha sido diseñado desde cero para ofrecer una experiencia fluida con NVDA, JAWS y Narrador de Windows:
• Anuncios en vivo: informa automáticamente sobre el estado de reproducción, cambios de canción, número de resultados de búsqueda, alertas y errores sin robar el foco del teclado.
• TabNavigation="Once": las listas utilizan navegación de un solo paso con Tab para saltar entre controles sin quedar atrapado elemento por elemento.
• Ayuda accesible y manual descargable: en la pestaña Ayuda, seleccione un tema en la lista izquierda con las flechas Arriba/Abajo y pulse Tab para leer el texto línea a línea o con Lectura continua (NVDA+Abajo / Insert+Abajo). También puede descargar el manual completo en formato TXT o PDF desde la misma sección.

Autor: Darko Tadić
Correo electrónico: {LicenseContentProvider.AuthorEmail}
Telegram: {LicenseContentProvider.AuthorTelegramUrl}
GitHub: {UpdateService.OfficialRepoUrl}
"""
        }
    ];

    private static List<HelpTopicItem> BuildItalianSections(string shortcutBlock) =>
    [
        new()
        {
            Id = "overview",
            Title = "1. Introduzione a Dare World Radio",
            Content = $"""
Dare World Radio {LicenseContentProvider.AppVersion} è un lettore radio internet gratuito e senza pubblicità per Windows, realizzato da Darko Tadić per ascoltare stazioni radio da tutto il mondo in modo semplice e immediato.

Il programma supporta 17 lingue dell'interfaccia ed è progettato per funzionare integralmente con tastiera, mouse e screen reader come NVDA, JAWS e Assistente vocale di Windows.

Struttura della finestra principale:
• Barra laterale sinistra: accesso immediato alle 18 schede di navigazione.
• Barra superiore: pulsante Indietro, Comandi vocali, Stazione casuale, Aggiorna database radio e barra di ricerca sempre disponibile.
• Area centrale: elenchi di continenti, paesi, città, generi, categorie, stazioni radio, registrazioni o cronologia.
• Barra inferiore del lettore: nome della stazione attiva, brano e artista in tempo reale, stato di connessione, durata, controlli di riproduzione, registrazione, preferiti e volume.

Premi F6 per spostare rapidamente il focus tra le aree principali (Navigazione → Ricerca → Elenchi → Lettore).
"""
        },
        new()
        {
            Id = "navigation",
            Title = "2. Navigazione e le 18 schede principali",
            Content = """
La barra di navigazione a sinistra include 18 schede disposte in ordine fisso:
1. Home: statistiche del database ed elenchi rapidi (Popolari, Ascoltate di recente e Preferite).
2. Tutte le stazioni: elenco completo con filtri multipli e paginazione.
3. Paesi: elenco dei paesi con il numero di stazioni disponibili.
4. Continenti: navigazione gerarchica per continente e paese.
5. Città: selezione rapida delle stazioni per città.
6. Generi musicali: esplorazione per genere musicale.
7. Lingue: stazioni raggruppate per lingua di trasmissione.
8. Categorie: suddivisione in Nazionali, Locali, Notizie, Musica, Sport e Intrattenimento.
9. Popolari: le stazioni più ascoltate con filtri avanzati.
10. Preferite: le tue stazioni salvate, organizzabili in categorie e riordinabili.
11. Ascoltate di recente: accesso rapido alle ultime stazioni riprodotte.
12. Le mie stazioni: i tuoi flussi personalizzati aggiunti manualmente.
13. Registrazioni: gestione e riproduzione delle registrazioni salvate.
14. Cronologia: registro cronologico degli ascolti.
15. Impostazioni: accesso alle 10 schede di configurazione.
16. Supporta lo sviluppo: informazioni per sostenere il progetto.
17. Informazioni: versione corrente, autore e controllo aggiornamenti.
18. Licenza: testo della licenza e note legali.

All'avvio del programma, il focus viene posizionato automaticamente sulla prima scheda (Home) per consentire la navigazione immediata con le frecce Su e Giù. Inoltre, il programma memorizza localmente la posizione del cursore negli elenchi, così al ritorno in una sezione ritroverai subito il punto lasciato.
"""
        },
        new()
        {
            Id = "search",
            Title = "3. Ricerca e filtraggio delle stazioni",
            Content = """
La barra di ricerca in alto è sempre accessibile da qualsiasi scheda.

Come cercare:
1. Premi Ctrl+F (oppure fai clic nel campo di ricerca) per attivare la ricerca.
2. Scegli l'ambito nel menu a sinistra: Tutto (nome, paese, genere), Nome stazione, Paese, Città o Genere.
3. Digita il termine cercato e premi Invio o il pulsante Cerca. La ricerca supporta caratteri latini, cirillici e corrispondenza senza accenti o segni diacritici. Il focus passa automaticamente all'elenco dei risultati e lo screen reader annuncia il numero di stazioni trovate.

Filtri avanzati (in Tutte le stazioni e Popolari):
• Filtri multipli combinabili per Continente, Paese, Città, Genere, Lingua e Categoria.
• Casella «Solo stazioni attive» per visualizzare solo flussi funzionanti.
• Ordinamento per popolarità, nome, numero di ascoltatori o stazioni aggiunte di recente.
• Paginazione selezionabile (100, 250, 500 o 1000 stazioni per pagina) con pulsanti Pagina precedente / successiva.
• Pulsante Cancella filtri per azzerare rapidamente testo di ricerca e filtri.
"""
        },
        new()
        {
            Id = "geography",
            Title = "4. Selezione per continente, paese e città",
            Content = """
Le stazioni provengono da Radio Browser API e sono memorizzate nella cache locale SQLite per garantire caricamenti rapidissimi e consultazione immediata.

Navigazione geografica:
• Continenti: seleziona un continente (Europa, Asia, Africa, Nord America, Sud America, Oceania), poi scegli un paese e infine la stazione.
• Paesi: seleziona un paese per aprire direttamente l'elenco delle sue stazioni.
• Città: filtra le emittenti in base alla città desiderata.

Da tastiera, usa le frecce Su/Giù per scorrere l'elenco, Invio o Freccia destra per entrare nel livello successivo e Backspace, Freccia sinistra o Alt+Sinistra per tornare indietro mantenendo la posizione del cursore.
"""
        },
        new()
        {
            Id = "playback",
            Title = "5. Riproduzione, registrazione e comandi vocali",
            Content = """
La riproduzione si basa sul motore audio integrato LibVLC, compatibile con flussi MP3, AAC, AAC+, OGG, OPUS, FLAC, WAV, M3U, PLS e HLS senza dover installare software aggiuntivo.

Controlli principali:
• Avvio riproduzione: seleziona una stazione e premi Invio, fai doppio clic oppure usa il pulsante Riproduci.
• Pausa / Riprendi: pulsante del lettore o Ctrl+P.
• Ferma: pulsante Ferma o Ctrl+S.
• Stazione successiva / precedente: pulsanti del lettore o Ctrl+Destra / Ctrl+Sinistra.
• Stazione casuale: pulsante in alto o Ctrl+L.
• Volume: Ctrl+Su (+5%), Ctrl+Giù (-5%), Ctrl+M (Disattiva/Attiva audio) o cursore del volume.
• Copia URL dello stream: barra degli strumenti, menu contestuale (Shift+F10) o Ctrl+Shift+C.

Registrazione:
• Avvia o interrompi la registrazione con Ctrl+Shift+R o dal lettore. Supporta MP3 (128, 192 o 320 kbps) e AVI per i flussi che includono video. Gestisci i file nella scheda Registrazioni (Ctrl+E).

Comandi vocali:
• Apri il pannello Comandi vocali dalla barra superiore o con Ctrl+Shift+V. Per proteggere la privacy, il microfono è disattivato per impostazione predefinita e ascolta solo quando lo attivi volontariamente.
"""
        },
        new()
        {
            Id = "favorites",
            Title = "6. Stazioni preferite e Le mie stazioni",
            Content = """
Stazioni preferite:
• Premi Ctrl+D o il pulsante Aggiungi/Rimuovi dai preferiti per salvare una stazione.
• Organizza i preferiti in categorie personalizzate (Crea, Rinomina, Elimina e Sposta nella categoria).
• Modifica l'ordine delle stazioni con i pulsanti Sposta su e Sposta giù.

Le mie stazioni:
• Aggiungi, modifica ed elimina manualmente indirizzi stream personalizzati, in modo indipendente dal database pubblico.
• Usa il pulsante Verifica stream (Test Stream) per controllare subito se l'indirizzo risponde correttamente.
• Preferiti e stazioni personalizzate vengono sempre conservati durante gli aggiornamenti del database e del programma.
"""
        },
        new()
        {
            Id = "mouse",
            Title = "7. Utilizzo del programma con il mouse",
            Content = """
Dare World Radio offre un'esperienza completa e intuitiva anche con il mouse:

• Schede di navigazione: fai clic su una qualsiasi delle 18 sezioni nella barra laterale sinistra.
• Clic singolo: seleziona una stazione, un paese o una registrazione senza avviarla subito.
• Doppio clic: avvia immediatamente la riproduzione di una stazione oppure apre un continente, un paese o una città.
• Menu contestuale (clic destro): fai clic con il tasto destro su una stazione per riprodurla, aggiungerla ai preferiti, copiare l'URL dello stream o verificarne la disponibilità.
• Pulsanti e cursori: usa i pulsanti della barra superiore e del lettore inferiore, e trascina o fai clic sul cursore del volume.
• Impostazioni: seleziona una delle 10 schede, modifica opzioni tramite caselle e menu a discesa, quindi fai clic su Salva modifiche o Ripristina predefiniti.
"""
        },
        new()
        {
            Id = "settings",
            Title = "8. Impostazioni del programma (tutte le 10 schede)",
            Content = """
La sezione Impostazioni comprende 10 schede ordinate in sequenza fissa (navigabili con clic o frecce Sinistra/Destra senza salti):
1. Generale: avvio con Windows, avvio ridotto a icona, dimensioni della finestra e lingua dell'interfaccia.
2. Riproduzione: volume predefinito, connessione automatica, riconnessione automatica, stream alternativo, metadati brano e comportamento alla chiusura.
3. Database radio: aggiornamento automatico, solo stazioni attive, aggiornamento manuale, caricamento nuove stazioni, pulizia duplicati e cache.
4. Aspetto: temi visivi (Chiaro, Scuro, Blu, Verde, Alto contrasto), dimensione carattere e opzione alto contrasto.
5. Accessibilità: annunci vocali NVDA/JAWS per riproduzione, brano e notifiche, oltre alla lingua dei comandi vocali.
6. Privacy: attivazione/disattivazione cronologia ascolti, cancellazione cronologia e pulizia dati locali.
7. Registrazione: cartella di salvataggio, formato (MP3/AVI) e bitrate MP3.
8. Aggiornamenti: verifica all'avvio, versione corrente, installazione automatica e download manuale.
9. Guida: questo manuale accessibile con esportazione in TXT e PDF.
10. Scorciatoie da tastiera: visualizzazione, personalizzazione, rilevamento conflitti e ripristino.

Il pulsante Salva modifiche salva tutte le opzioni e chiude automaticamente le Impostazioni tornando alla schermata precedente. Il pulsante Ripristina predefiniti riporta tutti i parametri ai valori di fabbrica.
"""
        },
        new()
        {
            Id = "languages",
            Title = "9. Cambio della lingua dell'applicazione",
            Content = """
Dare World Radio supporta 17 lingue dell'interfaccia:
Serbo (latino e cirillico), inglese, tedesco, francese, spagnolo, italiano, russo, croato, bosniaco, sloveno, macedone, cinese semplificato, arabo (con layout completo da destra a sinistra RTL), giapponese, portoghese, polacco e turco.

• Rilevamento automatico della lingua di Windows durante l'installazione: il programma di installazione rileva automaticamente la lingua del sistema operativo per configurare subito l'interfaccia più adatta.
• Cambio istantaneo: in Impostazioni → Generale seleziona la lingua desiderata dall'elenco. L'interfaccia, le etichette di accessibilità e la guida si aggiornano immediatamente senza perdere preferiti o configurazioni.
"""
        },
        new()
        {
            Id = "shortcuts",
            Title = "10. Scorciatoie da tastiera",
            Content = $"""
Scorciatoie attualmente attive:

{shortcutBlock}

Tasti principali di navigazione:
• F6: sposta il focus tra le aree principali (Navigazione → Ricerca → Elenchi → Lettore).
• Invio: riproduce la stazione selezionata o apre l'elemento corrente.
• Backspace / Alt+Sinistra: torna alla schermata o al livello precedente.
• Esc: chiude finestre di dialogo, menu o pannelli aperti.
• Shift+F10 o tasto Menu: apre il menu contestuale dell'elemento selezionato.

Puoi personalizzare qualsiasi scorciatoia nella scheda 10 (Scorciatoie da tastiera) delle Impostazioni, con controllo automatico dei conflitti, salvataggio immediato e ripristino singolo o completo.
"""
        },
        new()
        {
            Id = "updates",
            Title = "11. Controllo e aggiornamenti automatici",
            Content = """
Controlla la disponibilità di nuove versioni da Impostazioni → Aggiornamenti, dalla scheda Informazioni o premendo Ctrl+U.

Funzionamento dell'aggiornamento automatico:
• Supporta sia piccoli aggiornamenti sia nuove versioni principali in modo completamente automatico.
• Verifica l'integrità del pacchetto tramite checksum SHA-256 prima di procedere.
• Installazione automatica senza procedura guidata: nessuna finestra di scelta lingua, licenza o clic su «Avanti».
• Chiusura e riavvio automatici: l'applicazione si chiude da sola, installa la nuova versione e si riavvia automaticamente.
• Finestra di conferma post-aggiornamento: al riavvio appare un messaggio che conferma il completamento dell'aggiornamento.
• Pulizia automatica: rimuove automaticamente i vecchi file di installazione scaricati automaticamente.
• Ripristino automatico (rollback): in caso di errore, ripristina la versione precedente preservando sempre tutti i dati utente (preferiti, Le mie stazioni, impostazioni, scorciatoie, registrazioni e cronologia).
"""
        },
        new()
        {
            Id = "accessibility",
            Title = "12. Accessibilità (NVDA / JAWS) e contatti",
            Content = $"""
Dare World Radio è progettato per offrire piena accessibilità con NVDA, JAWS e Assistente vocale di Windows:
• Annunci live: comunica stato di riproduzione, cambio brano, numero di risultati di ricerca e avvisi senza sottrarre il focus della tastiera.
• TabNavigation="Once": gli elenchi utilizzano la navigazione Tab in un solo passaggio per spostarsi rapidamente tra le sezioni senza rimanere bloccati sugli elementi.
• Guida accessibile e manuale scaricabile: nella scheda Guida seleziona un argomento a sinistra con le frecce Su/Giù e premi Tab per leggere il contenuto riga per riga o con Leggi tutto (NVDA+Giù / Insert+Giù). Puoi inoltre scaricare il manuale completo in formato TXT o PDF.

Autore: Darko Tadić
E-mail: {LicenseContentProvider.AuthorEmail}
Telegram: {LicenseContentProvider.AuthorTelegramUrl}
GitHub: {UpdateService.OfficialRepoUrl}
"""
        }
    ];

    private static List<HelpTopicItem> BuildPortugueseSections(string shortcutBlock) =>
    [
        new()
        {
            Id = "overview",
            Title = "1. Introdução ao Dare World Radio",
            Content = $"""
O Dare World Radio {LicenseContentProvider.AppVersion} é um reprodutor gratuito e sem anúncios de rádio pela internet para Windows, desenvolvido por Darko Tadić para ouvir estações de todo o mundo com praticidade.

O programa conta com 17 idiomas de interface e suporte completo para teclado, mouse e leitores de tela NVDA, JAWS e Narrador do Windows.

Estrutura da janela principal:
• Barra lateral esquerda: acesso às 18 abas de navegação do aplicativo.
• Barra superior: botão Voltar, Comandos de voz, Estação aleatória, Atualizar banco de dados e barra de pesquisa sempre acessível.
• Área central: listas de continentes, países, cidades, gêneros, categorias, estações, gravações ou histórico.
• Barra inferior do reprodutor: nome da estação ativa, música e artista ao vivo, status da conexão, tempo decorrido, controles de reprodução, gravação, favoritos e volume.

Pressione F6 para alternar o foco rapidamente entre os painéis principais (Navegação → Pesquisa → Listas → Reprodutor).
"""
        },
        new()
        {
            Id = "navigation",
            Title = "2. Navegação e as 18 abas principais",
            Content = """
A barra de navegação à esquerda contém 18 abas em ordem fixa:
1. Início: estatísticas do banco de dados e listas rápidas (Populares, Ouvidas recentemente e Favoritas).
2. Todas as estações: lista completa com filtros combinados e paginação.
3. Países: relação de países com a quantidade de estações disponíveis.
4. Continentes: navegação hierárquica por continente e país.
5. Cidades: acesso direto às estações agrupadas por cidade.
6. Gêneros musicais: filtragem rápida por estilo musical.
7. Idiomas: estações organizadas pelo idioma da transmissão.
8. Categorias: classificação em Nacionais, Locais, Notícias, Música, Esportes e Entretenimento.
9. Populares: as estações mais ouvidas com filtros completos.
10. Favoritas: suas estações salvas, com categorias personalizadas e reordenação.
11. Ouvidas recentemente: retorno rápido às últimas estações reproduzidas.
12. Minhas estações: seus próprios links de transmissão adicionados manualmente.
13. Gravações: gerenciamento e reprodução dos arquivos gravados.
14. Histórico: registro cronológico de escuta.
15. Configurações: acesso às 10 abas de ajustes do aplicativo.
16. Apoiar o desenvolvimento: informações sobre como apoiar o projeto.
17. Sobre: versão atual, autor e verificação de atualizações.
18. Licença: termos da licença e avisos legais.

Ao iniciar o aplicativo, o foco do teclado é colocado automaticamente na primeira aba (Início) para permitir a navegação imediata com as setas Cima e Baixo. Além disso, o programa memoriza localmente a posição do cursor nas listas para retomar exatamente de onde você parou.
"""
        },
        new()
        {
            Id = "search",
            Title = "3. Pesquisa e filtragem de estações",
            Content = """
A barra de pesquisa no topo está disponível em qualquer seção do programa.

Como pesquisar:
1. Pressione Ctrl+F (ou clique no campo de pesquisa) para focar a busca.
2. Selecione o escopo no menu à esquerda: Tudo (nome, país, gênero), Nome da estação, País, Cidade ou Gênero.
3. Digite o termo desejado e pressione Enter ou o botão Pesquisar. A pesquisa aceita alfabeto latino, cirílico e correspondência sem acentos. O foco vai automaticamente para a lista de resultados e o leitor de tela anuncia o total encontrado.

Filtros avançados (em Todas as estações e Populares):
• Filtros múltiplos combináveis por Continente, País, Cidade, Gênero, Idioma e Categoria.
• Caixa «Somente estações ativas» para exibir apenas transmissões em funcionamento.
• Ordenação por popularidade, nome, número de ouvintes ou adicionadas recentemente.
• Paginação ajustável (100, 250, 500 ou 1000 por página) com botões Página anterior e Próxima página.
• Botão Limpar filtros para redefinir a pesquisa e todos os filtros ativos.
"""
        },
        new()
        {
            Id = "geography",
            Title = "4. Seleção por continente, país e cidade",
            Content = """
As estações são obtidas pela Radio Browser API e armazenadas localmente em cache SQLite, garantindo carregamento muito rápido e navegação ágil.

Exploração geográfica:
• Continentes: escolha um continente (Europa, Ásia, África, América do Norte, América do Sul, Oceania), depois o país e em seguida a estação.
• Países: selecione um país para abrir imediatamente todas as suas estações.
• Cidades: encontre estações diretamente pela cidade.

Com o teclado, use as setas Cima/Baixo para percorrer os itens, Enter ou Seta direita para avançar de nível, e Backspace, Seta esquerda ou Alt+Esquerda para voltar mantendo a posição do cursor.
"""
        },
        new()
        {
            Id = "playback",
            Title = "5. Reprodução, gravação e comandos de voz",
            Content = """
A reprodução utiliza o motor de áudio integrado LibVLC, com suporte nativo a transmissões MP3, AAC, AAC+, OGG, OPUS, FLAC, WAV, M3U, PLS e HLS sem necessidade de codecs externos.

Controles de reprodução:
• Iniciar reprodução: selecione uma estação e pressione Enter, dê um clique duplo ou acione o botão Reproduzir.
• Pausar / Retomar: botão do reprodutor ou Ctrl+P.
• Parar: botão Parar ou Ctrl+S.
• Próxima estação / anterior: botões do reprodutor ou Ctrl+Direita / Ctrl+Esquerda.
• Estação aleatória: botão no topo ou Ctrl+L.
• Volume: Ctrl+Cima (+5%), Ctrl+Baixo (-5%), Ctrl+M (Mudo) ou controle deslizante do reprodutor.
• Copiar URL do stream: barra de ferramentas, menu de contexto (Shift+F10) ou Ctrl+Shift+C.

Gravação:
• Inicie ou pare uma gravação com Ctrl+Shift+R ou no reprodutor. Suporta MP3 (128, 192 ou 320 kbps) e AVI quando o fluxo contém vídeo. Gerencie tudo na aba Gravações (Ctrl+E).

Comandos de voz:
• Abra o painel Comandos de voz pelo topo ou com Ctrl+Shift+V. Para sua privacidade, o microfone fica desligado por padrão e só escuta quando ativado por você.
"""
        },
        new()
        {
            Id = "favorites",
            Title = "6. Estações favoritas e Minhas estações",
            Content = """
Estações favoritas:
• Pressione Ctrl+D ou clique em Adicionar/Remover favorita para guardar qualquer estação.
• Organize suas favoritas em categorias personalizadas (Criar, Renomear, Excluir e Mover para categoria).
• Reordene a lista como preferir usando Mover para cima e Mover para baixo.

Minhas estações:
• Adicione, edite e remova manualmente seus próprios endereços de rádio, independentemente do catálogo público.
• Use o botão Testar transmissão (Test Stream) para verificar imediatamente se o stream está ativo.
• Favoritas e estações personalizadas são sempre preservadas ao atualizar o banco de dados ou o aplicativo.
"""
        },
        new()
        {
            Id = "mouse",
            Title = "7. Uso do programa com o mouse",
            Content = """
Todas as funções do Dare World Radio podem ser controladas de forma simples e direta com o mouse:

• Abas de navegação: clique em qualquer uma das 18 seções na barra lateral esquerda.
• Clique simples: seleciona uma estação, país ou gravação sem iniciar a reprodução.
• Clique duplo: reproduz imediatamente uma estação ou abre um continente, país ou cidade.
• Menu de contexto (botão direito): clique com o botão direito em qualquer estação para reproduzir, favoritar, copiar a URL ou testar o stream.
• Botões e controles deslizantes: utilize os botões da barra superior e do reprodutor inferior, e arraste ou clique na barra de volume.
• Configurações: clique em qualquer uma das 10 abas, ajuste caixas de seleção e listas suspensas, e use Salvar alterações ou Restaurar padrões.
"""
        },
        new()
        {
            Id = "settings",
            Title = "8. Configurações do programa (todas as 10 abas)",
            Content = """
A janela de Configurações reúne 10 abas em ordem fixa (navegáveis por clique ou setas Esquerda/Direita sem pulos):
1. Geral: iniciar com o Windows, iniciar minimizado, tamanho da janela e idioma do aplicativo.
2. Reprodução: volume padrão, conexão automática, reconexão automática, fluxo alternativo, metadados de faixas e ação ao fechar.
3. Banco de dados de rádio: intervalo de atualização automática, somente estações ativas, atualização manual, carregar novas estações, limpeza e cache.
4. Aparência: temas visuais (Claro, Escuro, Azul, Verde e Alto contraste), tamanho da fonte e modo de alto contraste.
5. Acessibilidade: anúncios ao vivo para NVDA/JAWS (reprodução, música e notificações) e idioma dos comandos de voz.
6. Privacidade: ativar/desativar histórico de reprodução, limpar histórico e limpar dados locais.
7. Gravação: pasta de gravações, formato (MP3/AVI) e taxa de bits MP3.
8. Atualizações: verificação ao iniciar, versão atual, instalador automático e download manual.
9. Ajuda: este manual completo acessível com exportação em TXT e PDF.
10. Atalhos de teclado: visualização, personalização, detecção de conflitos e redefinição.

O botão Salvar alterações grava todas as preferências e fecha automaticamente as Configurações. O botão Restaurar padrões redefine todas as opções para os valores originais de fábrica.
"""
        },
        new()
        {
            Id = "languages",
            Title = "9. Alteração do idioma do aplicativo",
            Content = """
O Dare World Radio oferece suporte a 17 idiomas de interface:
Sérvio (latino e cirílico), inglês, alemão, francês, espanhol, italiano, russo, croata, bósnio, esloveno, macedônio, chinês simplificado, árabe (com layout completo da direita para a esquerda RTL), japonês, português, polonês e turco.

• Detecção automática do idioma do Windows na instalação: o instalador identifica automaticamente o idioma do sistema operacional para configurar o programa corretamente desde o primeiro uso.
• Troca instantânea: acesse Configurações → Geral, escolha o idioma desejado na lista e aplique. Toda a interface, rótulos de acessibilidade e a ajuda são atualizados na hora sem perder dados.
"""
        },
        new()
        {
            Id = "shortcuts",
            Title = "10. Atalhos de teclado",
            Content = $"""
Atalhos ativos no momento:

{shortcutBlock}

Teclas essenciais de navegação:
• F6: alterna o foco entre os painéis principais (Navegação → Pesquisa → Listas → Reprodutor).
• Enter: reproduz a estação selecionada ou abre o item atual.
• Backspace / Alt+Esquerda: retorna à tela ou nível anterior.
• Escape: fecha diálogos, menus ou painéis abertos.
• Shift+F10 ou tecla Menu: abre o menu de contexto do item selecionado.

Você pode personalizar qualquer atalho na aba 10 (Atalhos de teclado) das Configurações, com verificação automática de conflitos, salvamento imediato e opção de redefinir um ou todos os atalhos.
"""
        },
        new()
        {
            Id = "updates",
            Title = "11. Verificação e atualizações automáticas",
            Content = """
Verifique atualizações em Configurações → Atualizações, na aba Sobre ou pressionando Ctrl+U.

Como funciona a atualização automática:
• Suporta tanto pequenas atualizações quanto grandes novas versões de forma totalmente automática.
• Validação criptográfica SHA-256 do pacote baixado antes da instalação.
• Instalação automática sem assistente: sem janelas de escolha de idioma, licença ou botões «Avançar».
• Fechamento e reinício automáticos: o aplicativo se fecha sozinho, instala a nova versão e reabre automaticamente.
• Diálogo de conclusão pós-atualização: após reiniciar, exibe uma confirmação informando que a atualização foi concluída com êxito.
• Limpeza automática: remove automaticamente arquivos instaladores antigos baixados anteriormente.
• Reversão automática (rollback): caso ocorra qualquer falha, a versão anterior é restaurada com segurança, preservando todos os seus dados (favoritas, Minhas estações, configurações, atalhos, gravações e histórico).
"""
        },
        new()
        {
            Id = "accessibility",
            Title = "12. Acessibilidade (NVDA / JAWS) e contato",
            Content = $"""
O Dare World Radio foi construído para total acessibilidade com NVDA, JAWS e Narrador do Windows:
• Anúncios ao vivo: informa status de reprodução, mudança de faixa, total de resultados da pesquisa e avisos sem roubar o foco do teclado.
• TabNavigation="Once": as listas utilizam navegação por Tab em um único passo, permitindo avançar rapidamente entre seções sem ficar preso nos itens.
• Ajuda acessível e manual para download: na aba Ajuda, escolha um tópico à esquerda com as setas Cima/Baixo e pressione Tab para ler linha por linha ou com Ler tudo (NVDA+Baixo / Insert+Baixo). O manual completo também pode ser baixado em formato TXT ou PDF.

Autor: Darko Tadić
E-mail: {LicenseContentProvider.AuthorEmail}
Telegram: {LicenseContentProvider.AuthorTelegramUrl}
GitHub: {UpdateService.OfficialRepoUrl}
"""
        }
    ];

    private static List<HelpTopicItem> BuildSlovenianSections(string shortcutBlock) =>
    [
        new()
        {
            Id = "overview",
            Title = "1. Predstavitev programa Dare World Radio",
            Content = $"""
Dare World Radio {LicenseContentProvider.AppVersion} je brezplačen Windows program brez oglasov, ki ga je ustvaril Darko Tadić za poslušanje spletnih radijskih postaj iz celega sveta.

Program podpira 17 jezikov uporabniškega vmesnika ter omogoča popolno upravljanje s tipkovnico, miško in bralniki zaslona NVDA, JAWS ter Windows Narrator.

Glavni deli okna:
• Leva navigacijska vrstica: hiter dostop do vseh 18 navigacijskih zavihkov.
• Zgornja vrstica: gumb Nazaj, Glasovni ukazi, Naključna postaja, Osveži bazo postaj in vedno dostopno iskalno polje.
• Osrednji del: seznami celin, držav, mest, žanrov, kategorij, radijskih postaj, posnetkov ali zgodovine.
• Spodnja vrstica predvajalnika: ime aktivne postaje, skladba in izvajalec v živo, stanje povezave, čas predvajanja, gumbi za predvajanje, snemanje, priljubljene in glasnost.

S tipko F6 hitro preklapljate fokus med glavnimi območji okna (Navigacija → Iskanje → Seznami → Predvajalnik).
"""
        },
        new()
        {
            Id = "navigation",
            Title = "2. Navigacija in vseh 18 zavihkov",
            Content = """
Leva navigacijska vrstica vsebuje 18 zavihkov v stalnem vrstnem redu:
1. Domov: statistika baze ter trije hitri seznami (Priljubljene po poslušanosti, Nedavno predvajane in Moje priljubljene).
2. Vse postaje: celoten seznam z večkratnimi filtri in oštevilčenjem strani.
3. Države: seznam držav s številom razpoložljivih postaj.
4. Celine: hierarhično brskanje po celinah in državah.
5. Mesta: neposredno brskanje postaj po mestih.
6. Glasbeni žanri: hitro filtriranje po glasbeni zvrsti.
7. Jeziki: postaje, razvrščene po jeziku oddajanja.
8. Kategorije: nacionalne, lokalne, novice, glasba, šport in zabava.
9. Priljubljene (Popularne): najbolj poslušane postaje z naprednimi filtri.
10. Priljubljene postaje: vaše shranjene postaje s kategorijami in lastnim vrstnim redom.
11. Nedavno predvajane: hiter dostop do zadnjih poslušanih postaj.
12. Moje postaje: ročno dodani lastni tokovi.
13. Posnetki: upravljanje in predvajanje shranjenih posnetkov.
14. Zgodovina: kronološki pregled poslušanja.
15. Nastavitve: dostop do vseh 10 zavihkov nastavitev.
16. Podpri razvoj: informacije o podpori projektu.
17. O programu: trenutna različica, avtor in preverjanje posodobitev.
18. Licenca: licenčni pogoji in pravna obvestila.

Ob zagonu programa se fokus samodejno postavi na prvi zavihek (Domov), zato se lahko takoj pomikate s puščicama Gor in Dol. Program si lokalno zapomni položaj kazalca na seznamih, tako da ob vrnitvi nadaljujete točno tam, kjer ste končali.
"""
        },
        new()
        {
            Id = "search",
            Title = "3. Iskanje in filtriranje radijskih postaj",
            Content = """
Iskalno polje na vrhu okna je dostopno iz vsakega zavihka.

Kako iskati:
1. Pritisnite Ctrl+F (ali kliknite v iskalno polje) za fokus na iskanje.
2. V spustnem meniju na levi izberite obseg iskanja: Vse (ime, država, žanr), Ime postaje, Država, Mesto ali Žanr.
3. Vnesite iskani pojem in pritisnite Enter ali gumb Išči. Iskanje podpira latinico, cirilico in iskanje brez šumnikov. Fokus se samodejno premakne na rezultate, bralnik zaslona pa najavi število najdenih postaj.

Napredni filtri (v razdelkih Vse postaje in Popularne):
• Večkratni kombinirani filtri za Celino, Državo, Mesto, Žanr, Jezik in Kategorijo.
• Potrditveno polje »Samo aktivne postaje« prikaže le delujoče tokove.
• Razvrščanje po priljubljenosti, imenu, številu poslušalcev ali nedavno dodanih postajah.
• Oštevilčenje strani (100, 250, 500 ali 1000 postaj na stran) z gumboma Prejšnja in Naslednja stran.
• Gumb Počisti filtre ponastavi iskalni niz in vse aktivne filtre.
"""
        },
        new()
        {
            Id = "geography",
            Title = "4. Izbira celine, države in mesta",
            Content = """
Postaje se prenašajo iz odprtega vira Radio Browser API in se hranijo v lokalnem predpomnilniku SQLite, kar zagotavlja zelo hitro nalaganje in odzivno brskanje.

Geografska navigacija:
• Celine: najprej izberite celino (Evropa, Azija, Afrika, Severna Amerika, Južna Amerika, Oceanija), nato državo in nazadnje postajo.
• Države: izberite katero koli državo za takojšen prikaz njenih postaj.
• Mesta: poiščite postaje neposredno po mestu oddajanja.

S tipkovnico se pomikajte s puščicama Gor/Dol, za vstop pritisnite Enter ali Puščico desno, za vrnitev nazaj pa Backspace, Puščico levo ali Alt+Levo.
"""
        },
        new()
        {
            Id = "playback",
            Title = "5. Predvajanje, snemanje in glasovni ukazi",
            Content = """
Predvajanje poganja vgrajeni zvočni motor LibVLC, ki neposredno podpira tokove MP3, AAC, AAC+, OGG, OPUS, FLAC, WAV, M3U, PLS in HLS brez dodatnih kodekov.

Upravljanje predvajanja:
• Zagon predvajanja: izberite postajo in pritisnite Enter, dvokliknite nanjo ali pritisnite gumb Predvajaj.
• Premor / Nadaljuj: gumb v predvajalniku ali Ctrl+P.
• Ustavi: gumb Ustavi ali Ctrl+S.
• Naslednja / Prejšnja postaja: gumba v predvajalniku ali Ctrl+Desno / Ctrl+Levo.
• Naključna postaja: gumb v zgornji vrstici ali Ctrl+L.
• Glasnost: Ctrl+Gor (+5 %), Ctrl+Dol (-5 %), Ctrl+M (Utišaj) ali drsnik glasnosti.
• Kopiraj URL toka: gumb v orodni vrstici, kontekstni meni (Shift+F10) ali Ctrl+Shift+C.

Snemanje programa:
• Začnite ali ustavite snemanje s Ctrl+Shift+R ali gumbom v predvajalniku. Podprta sta formata MP3 (128, 192 ali 320 kbps) in AVI (če tok vsebuje video). Posnetke urejate v zavihku Posnetki (Ctrl+E).

Glasovni ukazi:
• Odprite ploščo Glasovni ukazi na vrhu okna ali s Ctrl+Shift+V. Zaradi zasebnosti je mikrofon privzeto izklopljen in posluša samo, ko to sami vklopite.
"""
        },
        new()
        {
            Id = "favorites",
            Title = "6. Priljubljene postaje in Moje postaje",
            Content = """
Priljubljene postaje:
• Pritisnite Ctrl+D ali gumb Dodaj/Odstrani priljubljeno za shranjevanje postaje.
• Organizirajte priljubljene v lastne kategorije (Nova, Preimenuj, Izbriši, Premakni v kategorijo).
• Spreminjajte vrstni red z gumboma Premakni gor in Premakni dol.

Moje postaje:
• Ročno dodajajte, urejajte in brišite lastne URL-je radijskih tokov, neodvisno od javne baze.
• Z gumbom Preizkusi tok (Test Stream) takoj preverite, ali povezava deluje.
• Priljubljene in Moje postaje ostanejo vedno shranjene ob osveževanju baze in posodobitvah programa.
"""
        },
        new()
        {
            Id = "mouse",
            Title = "7. Uporaba programa z miško",
            Content = """
Poleg popolnega upravljanja s tipkovnico je celoten program udobno uporaben tudi z miško:

• Navigacijski zavihki: kliknite na katerega koli od 18 zavihkov v levi vrstici.
• En klik: označi postajo, državo ali posnetek brez takojšnjega predvajanja.
• Dvoklik: takoj zažene predvajanje izbrane postaje ali odpre celino, državo oziroma mesto.
• Desni klik (kontekstni meni): prikaže ukaze za predvajanje, dodajanje med priljubljene, kopiranje URL-ja ali preverjanje toka.
• Gumbi in drsniki: uporabljajte gumbe v zgornji vrstici in spodnjem predvajalniku ter povlecite ali kliknite drsnik za glasnost.
• Nastavitve: kliknite kateri koli od 10 zavihkov, prilagodite možnosti in kliknite Shrani spremembe ali Ponastavi na privzeto.
"""
        },
        new()
        {
            Id = "settings",
            Title = "8. Nastavitve programa (vseh 10 zavihkov)",
            Content = """
Nastavitve vsebujejo 10 zavihkov v strogem vrstnem redu (premikanje s klikom ali puščicama Levo/Desno brez preskakovanja):
1. Splošno: zagon z Windows, pomanjšan zagon, položaj okna in jezik vmesnika.
2. Predvajanje: privzeta glasnost, samodejna povezava, samodejni ponovni priklop, nadomestni tok, podatki o skladbi in ravnanje ob zapiranju.
3. Baza postaj: samodejno osveževanje, samo aktivne postaje, ročno osveževanje, nalaganje novih postaj, čiščenje in predpomnilnik.
4. Videz: 5 tem (Svetla, Temna, Modra, Zelena, Visoki kontrast), velikost pisave in stikalo za visoki kontrast.
5. Dostopnost: najave v živo za NVDA/JAWS (predvajanje, skladba, obvestila) ter jezik glasovnih ukazov.
6. Zasebnost: vklop/izklop zgodovine poslušanja, brisanje zgodovine in lokalnih podatkov.
7. Snemanje: mapa za posnetke, format (MP3/AVI) in bitna hitrost MP3.
8. Posodobitve: preverjanje ob zagonu, trenutna različica, samodejna namestitev in ročni prenos.
9. Pomoč: ta dostopni priročnik in prenos v obliki TXT ali PDF.
10. Bližnjice na tipkovnici: pregled, prilagajanje, zaznavanje konfliktov in ponastavitev.

Gumb Shrani spremembe shrani vse nastavitve in samodejno zapre Nastavitve. Gumb Ponastavi na privzeto povrne tovarniške vrednosti.
"""
        },
        new()
        {
            Id = "languages",
            Title = "9. Sprememba jezika aplikacije",
            Content = """
Dare World Radio podpira 17 jezikov vmesnika:
srbščino (latinica in cirilica), angleščino, nemščino, francoščino, španščino, italijanščino, ruščino, hrvaščino, bosanščino, slovenščino, makedonščino, poenostavljeno kitajščino, arabščino (popolna postavitev od desne proti levi RTL), japonščino, portugalščino, poljščino in turščino.

• Samodejno zaznavanje jezika operacijskega sistema Windows med namestitvijo samodejno izbere ustrezen začetni jezik.
• Takojšnja zamenjava: v Nastavitve → Splošno izberite želeni jezik. Vmesnik, oznake za bralnike zaslona in pomoč se posodobijo nemudoma brez izgube podatkov.
"""
        },
        new()
        {
            Id = "shortcuts",
            Title = "10. Bližnjice na tipkovnici",
            Content = $"""
Trenutno aktivne bližnjice:

{shortcutBlock}

Osnovne navigacijske tipke:
• F6: preklop fokusa med glavnimi deli okna (Navigacija → Iskanje → Seznami → Predvajalnik).
• Enter: predvajanje izbrane postaje ali odpiranje elementa.
• Backspace / Alt+Levo: vrnitev na prejšnji pogled ali raven.
• Escape: zapiranje pogovornih oken, menijev ali plošč.
• Shift+F10 ali tipka Menu: odpiranje kontekstnega menija.

Vsako bližnjico lahko prilagodite v 10. zavihku Nastavitev (Bližnjice na tipkovnici), kjer program samodejno preverja konflikte, sproti shranjuje veljavne spremembe in omogoča ponastavitev posamezne ali vseh bližnjic.
"""
        },
        new()
        {
            Id = "updates",
            Title = "11. Preverjanje in samodejne posodobitve",
            Content = """
Posodobitve preverite v Nastavitve → Posodobitve, v zavihku O programu ali s bližnjico Ctrl+U.

Kako deluje samodejno posodabljanje:
• Podpira tako manjše popravke kot večje nove različice popolnoma samodejno.
• Pred namestitvijo preveri pristnost paketa z zgoščevalno vsoto SHA-256.
• Samodejna namestitev brez čarovnika: brez izbire jezika, licenčnih korakov ali klikanja gumbov »Naprej«.
• Samodejno zapiranje in ponovni zagon: program se sam zapre, namesti novo različico in se samodejno znova odpre.
• Pogovorno okno po posodobitvi potrdi uspešno nadgradnjo.
• Samodejno čiščenje samodejno odstrani stare predhodno prenesene namestitvene datoteke.
• Samodejna povrnitev (rollback) ob morebitni napaki varno povrne prejšnjo različico in ohrani vse vaše podatke (priljubljene, Moje postaje, nastavitve, bližnjice, posnetke in zgodovino).
"""
        },
        new()
        {
            Id = "accessibility",
            Title = "12. Dostopnost (NVDA / JAWS) in kontakt",
            Content = $"""
Dare World Radio je zasnovan za popolno dostopnost z bralniki NVDA, JAWS in Windows Narrator:
• Najave v živo: obveščajo o stanju predvajanja, spremembi skladbe, številu zadetkov iskanja in obvestilih brez kraje fokusa.
• TabNavigation="Once": seznami uporabljajo enokoračno premikanje s tipko Tab, tako da lahko hitro prehajate med območji brez zatikanja po posameznih vrsticah.
• Dostopna pomoč in prenosljiv priročnik: v zavihku Pomoč levo izberite temo s puščicama Gor/Dol, nato pritisnite Tab za branje besedila vrstico za vrstico ali z ukazom Preberi vse (NVDA+Dol / Insert+Dol). Celoten priročnik lahko prenesete tudi v obliki TXT ali PDF.

Avtor: Darko Tadić
E-pošta: {LicenseContentProvider.AuthorEmail}
Telegram: {LicenseContentProvider.AuthorTelegramUrl}
GitHub: {UpdateService.OfficialRepoUrl}
"""
        }
    ];

    private static List<HelpTopicItem> BuildMacedonianSections(string shortcutBlock) =>
    [
        new()
        {
            Id = "overview",
            Title = "1. Вовед во Dare World Radio",
            Content = $"""
Dare World Radio {LicenseContentProvider.AppVersion} е бесплатна Windows програма без реклами од авторот Дарко Тадиќ (Darko Tadić) за слушање интернет радио станици од целиот свет.

Апликацијата поддржува 17 јазици на интерфејсот и е целосно прилагодена за работа со тастатура, глувче и читачи на екран NVDA, JAWS и Windows Narrator.

Главни делови на прозорецот:
• Лева навигациска лента: пристап до сите 18 навигациски јазичиња.
• Горна лента: копче Назад, Гласовни команди, Случајна станица, Освежи база на станици и секогаш достапно поле за пребарување.
• Средишен дел: листи со континенти, држави, градови, жанрови, категории, радио станици, снимки или историја.
• Долна лента на плеерот: назив на активната станица, тековна песна и изведувач, статус на поврзување, времетраење, контроли за репродукција, снимање, омилени и јачина на звук.

Притиснете F6 за брзо префрлување на фокусот меѓу главните целини (Навигација → Пребарување → Листи → Плеер).
"""
        },
        new()
        {
            Id = "navigation",
            Title = "2. Навигација и сите 18 јазичиња",
            Content = """
Левата навигациска лента содржи 18 јазичиња по фиксен редослед:
1. Почетна: статистика на базата и три брзи листи (Популарни, Неодамна слушани и Омилени).
2. Сите станици: целосен список со комбинирани филтри и страницирање.
3. Држави: список на држави со број на достапни станици.
4. Континенти: хиерархиско прегледување по континент и држава.
5. Градови: директен избор на станици по град.
6. Музички жанрови: брзо филтрирање по музички стил.
7. Јазици: станици групирани според јазикот на емитување.
8. Категории: Национални, Локални, Вести, Музика, Спорт и Забава.
9. Популарни: најслушани станици со целосни филтри.
10. Омилени: вашите зачувани станици со прилагодени категории и промена на редослед.
11. Неодамна слушани: брз пристап до последните слушани станици.
12. Мои станици: рачно додадени сопствени стримови.
13. Снимки: управување и репродукција на зачуваните снимки.
14. Историја: хронолошки запис на слушањето.
15. Поставки: пристап до сите 10 јазичиња за конфигурација.
16. Поддржи развој: информации за поддршка на проектот.
17. За програмата: тековна верзија, автор и проверка за ажурирања.
18. Лиценца: услови за користење и правни информации.

При стартување на програмата, фокусот автоматски се поставува на првото јазиче (Почетна) за веднаш да можете да се движите со стрелките Горе и Долу. Програмата локално ја памети позицијата на курсорот во листите, па при враќање продолжувате точно таму каде што сте застанале.
"""
        },
        new()
        {
            Id = "search",
            Title = "3. Пребарување и филтрирање радио станици",
            Content = """
Полето за пребарување на врвот на прозорецот е достапно од секоја секција.

Како да пребарувате:
1. Притиснете Ctrl+F (или кликнете во полето за пребарување).
2. Изберете опсег на пребарување од паѓачката листа лево: Сите полиња (име, држава, жанр), Име на станица, Држава, Град или Жанр.
3. Внесете поим и притиснете Enter или копчето Пребарај. Пребарувањето поддржува латиница, кирилица и пребарување без дијакритички знаци. Фокусот автоматски преминува на резултатите, а читачот на екран го најавува бројот на пронајдени станици.

Дополнителни филтри (во Сите станици и Популарни):
• Повеќекратни комбинирани филтри за Континент, Држава, Град, Жанр, Јазик и Категорија.
• Опција „Само активни станици“ за прикажување само исправни стримови.
• Сортирање по популарност, назив, број на слушатели или неодамна додадени станици.
• Страницирање (100, 250, 500 или 1000 станици по страница) со копчиња Претходна и Следна страница.
• Копче Исчисти филтри за поништување на сите активни филтри и текстот.
"""
        },
        new()
        {
            Id = "geography",
            Title = "4. Избор на континент, држава и град",
            Content = """
Радио станиците се преземаат од Radio Browser API и се чуваат во локална SQLite кеш-база, што овозможува многу брзо вчитување и течно прелистување.

Географска навигација:
• Континенти: прво изберете континент (Европа, Азија, Африка, Северна Америка, Јужна Америка, Океанија), потоа држава, па станица.
• Држави: изберете држава за веднаш да ги видите нејзините станици.
• Градови: пронајдете станици директно според градот.

Со тастатура користете стрелки Горе/Долу за движење, Enter или Стрелка десно за влез во следното ниво, и Backspace, Стрелка лево или Alt+Лево за враќање назад со зачувана позиција.
"""
        },
        new()
        {
            Id = "playback",
            Title = "5. Репродукција, снимање и гласовни команди",
            Content = """
Репродукцијата користи вграден LibVLC аудио мотор со директна поддршка за MP3, AAC, AAC+, OGG, OPUS, FLAC, WAV, M3U, PLS и HLS стримови без дополнителни кодеци.

Контроли за репродукција:
• Стартување: изберете станица и притиснете Enter, кликнете двапати или активирајте го копчето Пушти.
• Паузирај / Продолжи: копче во плеерот или Ctrl+P.
• Запри: копче Запри или Ctrl+S.
• Следна / Претходна станица: копчиња во плеерот или Ctrl+Десно / Ctrl+Лево.
• Случајна станица: копче на врвот или Ctrl+L.
• Јачина на звук: Ctrl+Горе (+5%), Ctrl+Долу (-5%), Ctrl+M (Исклучи/вклучи звук) или лизгач за звук.
• Копирај URL на стрим: алатник, контекстно мени (Shift+F10) или Ctrl+Shift+C.

Снимање програма:
• Започнете или запрете снимање со Ctrl+Shift+R или од плеерот. Поддржува MP3 (128, 192 или 320 kbps) и AVI за видео стримови. Со снимките управувате во Снимки (Ctrl+E).

Гласовни команди:
• Отворете го панелот Гласовни команди од горната лента или со Ctrl+Shift+V. Заради приватност, микрофонот е стандардно исклучен и слуша само кога вие ќе го вклучите.
"""
        },
        new()
        {
            Id = "favorites",
            Title = "6. Омилени станици и Мои станици",
            Content = """
Омилени станици:
• Притиснете Ctrl+D или копчето Додај/Отстрани омилена за зачувување на станицата.
• Организирајте ги омилените во сопствени категории (Нова, Преименувај, Избриши, Премести во категорија).
• Менувајте го редоследот со копчињата Премести горе и Премести долу.

Мои станици:
• Рачно додавајте, уредувајте и бришете сопствени URL адреси независно од јавната база.
• Користете го копчето Тестирај стрим (Test Stream) за веднаш да проверите дали адресата е активна.
• Омилените и Моите станици секогаш се зачувуваат при освежување на базата и ажурирања на програмата.
"""
        },
        new()
        {
            Id = "mouse",
            Title = "7. Користење на програмата со глувче",
            Content = """
Сите можности на Dare World Radio се целосно и едноставно достапни и со глувче:

• Навигациски јазичиња: кликнете на кое било од 18-те јазичиња во левата лента.
• Еден клик: избира станица, држава или снимка без веднаш да започне репродукција.
• Двоен клик: веднаш пушта станица или отвора континент, држава или град.
• Десен клик (контекстно мени): овозможува репродукција, додавање во омилени, копирање URL или проверка на стримот.
• Копчиња и лизгачи: користете ги копчињата во горната и долната лента и лизгачот за јачина на звук.
• Поставки: кликнете на кое било од 10-те јазичиња, изберете опции и кликнете Зачувај промени или Врати стандардни поставки.
"""
        },
        new()
        {
            Id = "settings",
            Title = "8. Поставки на програмата (сите 10 јазичиња)",
            Content = """
Поставките имаат 10 јазичиња по точен редослед (навигација со клик или стрелки Лево/Десно без прескокнување):
1. Општи: стартување со Windows, минимизиран старт, големина на прозорец и јазик на интерфејсот.
2. Репродукција: стандардна јачина, автоматско поврзување, повторно поврзување, резервен стрим, податоци за песна и однесување при затворање.
3. База на станици: автоматско освежување, само активни станици, рачно освежување, вчитување нови станици, чистење дупликати и кеш.
4. Изглед: 5 теми (Светла, Темна, Сина, Зелена, Висок контраст), големина на фонт и опција за висок контраст.
5. Пристапност: најави во живо за NVDA/JAWS (репродукција, песна, известувања) и јазик за гласовни команди.
6. Приватност: вклучување/исклучување на историјата, бришење историја и локални податоци.
7. Снимање: папка за снимки, формат (MP3/AVI) и MP3 битрејт.
8. Ажурирања: проверка при старт, тековна верзија, автоматска инсталација и рачно преземање.
9. Помош: ова пристапно упатство и преземање во TXT и PDF формат.
10. Кратенки на тастатура: преглед, прилагодување, откривање конфликти и ресетирање.

Копчето Зачувај промени ги снима измените и автоматски ги затвора Поставките. Копчето Врати стандардни поставки ги враќа фабричките вредности.
"""
        },
        new()
        {
            Id = "languages",
            Title = "9. Промена на јазикот на апликацијата",
            Content = """
Dare World Radio поддржува 17 јазици на интерфејсот:
српски (латиница и кирилица), англиски, германски, француски, шпански, италијански, руски, хрватски, босански, словенечки, македонски, поедноставен кинески, арапски (целосен RTL распоред од десно кон лево), јапонски, португалски, полски и турски.

• Автоматско препознавање на јазикот на Windows при инсталацијата веднаш го поставува соодветниот почетен јазик.
• Моментална промена: во Поставки → Општи изберете јазик од листата. Интерфејсот, ознаките за читачи на екран и помошта се менуваат веднаш без губење податоци.
"""
        },
        new()
        {
            Id = "shortcuts",
            Title = "10. Кратенки на тастатура",
            Content = $"""
Тековно активни кратенки:

{shortcutBlock}

Основни навигациски тастери:
• F6: префрлување фокус меѓу главните панели (Навигација → Пребарување → Листи → Плеер).
• Enter: пуштање избрана станица или отворање ставка.
• Backspace / Alt+Лево: враќање на претходниот приказ или ниво.
• Escape: затворање дијалози, менија или панели.
• Shift+F10 или тастер Menu: отворање контекстно мени.

Секоја кратенка може да се промени на 10-тото јазиче (Кратенки на тастатура) во Поставки, со автоматска проверка за конфликти, веднаш зачувување и опција за враќање на поединечни или сите стандардни кратенки.
"""
        },
        new()
        {
            Id = "updates",
            Title = "11. Проверка и автоматски ажурирања",
            Content = """
Проверете нови верзии во Поставки → Ажурирања, во јазичето За програмата или со Ctrl+U.

Како функционира автоматското ажурирање:
• Целосно автоматски поддржува и мали ажурирања и големи нови верзии.
• Криптографска SHA-256 верификација на преземениот пакет пред инсталација.
• Автоматска инсталација без волшебник: без прозорци за јазик, лиценца или кликнување „Следно“.
• Автоматско затворање и рестартирање: програмата сама се затвора, ја инсталира новата верзија и автоматски повторно се покренува.
• Дијалог за завршено ажурирање по рестартирањето потврдува дека надградбата успеала.
• Автоматско чистење ги отстранува старите автоматски преземени инсталациони датотеки.
• Автоматско враќање (rollback): при грешка безбедно се враќа претходната верзија, при што сите ваши податоци (омилени, Мои станици, поставки, кратенки, снимки и историја) остануваат зачувани.
"""
        },
        new()
        {
            Id = "accessibility",
            Title = "12. Пристапност (NVDA / JAWS) и контакт",
            Content = $"""
Dare World Radio е изработен со целосна поддршка за NVDA, JAWS и Windows Narrator:
• Најави во живо: автоматски известува за статусот на репродукција, промена на песна, број на резултати од пребарување и грешки без одземање на фокусот.
• TabNavigation="Once": листите користат едночекорна Tab навигација за брзо движење меѓу областите без заглавување.
• Пристапна помош и упатство за преземање: во Помош изберете тема лево со стрелките Горе/Долу, па притиснете Tab за читање ред по ред или целосно читање (NVDA+Долу / Insert+Долу). Целосното упатство може да се преземе во TXT или PDF формат.

Автор: Darko Tadić
Е-пошта: {LicenseContentProvider.AuthorEmail}
Telegram: {LicenseContentProvider.AuthorTelegramUrl}
GitHub: {UpdateService.OfficialRepoUrl}
"""
        }
    ];

    private static List<HelpTopicItem> BuildPolishSections(string shortcutBlock) =>
    [
        new()
        {
            Id = "overview",
            Title = "1. Wprowadzenie do Dare World Radio",
            Content = $"""
Dare World Radio {LicenseContentProvider.AppVersion} to darmowy i pozbawiony reklam odtwarzacz radia internetowego dla systemu Windows, stworzony przez Darko Tadicia (Darko Tadić) do słuchania stacji z całego świata.

Aplikacja obsługuje 17 języków interfejsu i zapewnia pełne wsparcie dla klawiatury, myszy oraz czytników ekranu NVDA, JAWS i Narrator Windows.

Główne elementy okna:
• Lewy pasek nawigacji: szybki dostęp do wszystkich 18 kart nawigacyjnych.
• Górny pasek: przycisk Wstecz, Polecenia głosowe, Losowa stacja, Odśwież bazę stacji oraz zawsze dostępne pole wyszukiwania.
• Obszar środkowy: listy kontynentów, krajów, miast, gatunków, kategorii, stacji radiowych, nagrań lub historii.
• Dolny pasek odtwarzacza: nazwa aktywnej stacji, bieżący utwór i wykonawca, status połączenia, czas odtwarzania, przyciski odtwarzania, nagrywania, ulubionych i głośności.

Naciśnij klawisz F6, aby szybko przełączać fokus między głównymi obszarami okna (Nawigacja → Wyszukiwanie → Listy → Odtwarzacz).
"""
        },
        new()
        {
            Id = "navigation",
            Title = "2. Nawigacja i wszystkie 18 kart",
            Content = """
Lewy pasek nawigacji zawiera 18 kart w stałej kolejności:
1. Start: statystyki bazy oraz szybkie listy (Popularne, Ostatnio słuchane i Ulubione).
2. Wszystkie stacje: pełny katalog z wieloma filtrami i stronicowaniem.
3. Kraje: lista krajów wraz z liczbą dostępnych stacji.
4. Kontynenty: hierarchiczne przeglądanie według kontynentu i kraju.
5. Miasta: szybkie wybieranie stacji według miasta.
6. Gatunki muzyczne: filtrowanie według gatunku muzyki.
7. Języki: stacje pogrupowane według języka nadawania.
8. Kategorie: Ogólnokrajowe, Lokalne, Wiadomości, Muzyka, Sport i Rozrywka.
9. Popularne: najchętniej słuchane stacje z pełnym zestawem filtrów.
10. Ulubione: zapisane stacje z własnymi kategoriami i zmianą kolejności.
11. Ostatnio słuchane: szybki powrót do ostatnio odtwarzanych stacji.
12. Moje stacje: własne adresy strumieni dodane ręcznie.
13. Nagrania: zarządzanie i odtwarzanie zapisanych nagrań.
14. Historia: chronologiczny zapis słuchania.
15. Ustawienia: dostęp do wszystkich 10 kart konfiguracji.
16. Wesprzyj rozwój: informacje o wsparciu projektu.
17. O programie: aktualna wersja, autor i sprawdzanie aktualizacji.
18. Licencja: warunki licencji i informacje prawne.

Po uruchomieniu programu fokus klawiatury automatycznie ustawia się na pierwszej karcie (Start), co pozwala natychmiast nawigować strzałkami w górę i w dół. Program lokalnie zapamiętuje pozycję kursora na listach, więc po powrocie do sekcji wracasz dokładnie w to samo miejsce.
"""
        },
        new()
        {
            Id = "search",
            Title = "3. Wyszukiwanie i filtrowanie stacji radiowych",
            Content = """
Pole wyszukiwania u góry okna jest dostępne w każdej sekcji programu.

Jak wyszukiwać:
1. Naciśnij Ctrl+F (lub kliknij pole wyszukiwania), aby ustawić fokus w wyszukiwarce.
2. Wybierz zakres na liście po lewej stronie: Wszystko (nazwa, kraj, gatunek), Nazwa stacji, Kraj, Miasto lub Gatunek.
3. Wpisz szukaną frazę i naciśnij Enter lub przycisk Szukaj. Wyszukiwarka obsługuje alfabet łaciński, cyrylicę oraz wyszukiwanie bez znaków diakrytycznych. Fokus automatycznie przechodzi do listy wyników, a czytnik ekranu ogłasza liczbę znalezionych stacji.

Zaawansowane filtry (w kartach Wszystkie stacje i Popularne):
• Łączone wielokrotne filtry: Kontynent, Kraj, Miasto, Gatunek, Język i Kategoria.
• Pole wyboru „Tylko aktywne stacje”, wyświetlające wyłącznie działające strumienie.
• Sortowanie według popularności, nazwy, liczby słuchaczy lub ostatnio dodanych.
• Stronicowanie (100, 250, 500 lub 1000 stacji na stronę) oraz przyciski Poprzednia / Następna strona.
• Przycisk Wyczyść filtry resetujący tekst wyszukiwania i wszystkie aktywne filtry.
"""
        },
        new()
        {
            Id = "geography",
            Title = "4. Wybór kontynentu, kraju i miasta",
            Content = """
Stacje pobierane są z Radio Browser API i zapisywane lokalnie w pamięci podręcznej SQLite, co zapewnia błyskawiczne wczytywanie i płynne przeglądanie.

Nawigacja geograficzna:
• Kontynenty: wybierz kontynent (Europa, Azja, Afryka, Ameryka Północna, Ameryka Południowa, Oceania), następnie kraj, a potem stację.
• Kraje: wybierz dowolny kraj, aby od razu otworzyć jego stacje.
• Miasta: przeglądaj stacje bezpośrednio według miasta.

Na klawiaturze używaj strzałek Góra/Dół do przewijania, klawisza Enter lub Strzałki w prawo do wejścia na niższy poziom oraz Backspace, Strzałki w lewo lub Alt+Lewo do powrotu z zachowaniem pozycji.
"""
        },
        new()
        {
            Id = "playback",
            Title = "5. Odtwarzanie, nagrywanie i polecenia głosowe",
            Content = """
Odtwarzanie działa w oparciu o wbudowany silnik audio LibVLC obsługujący bezpośrednio strumienie MP3, AAC, AAC+, OGG, OPUS, FLAC, WAV, M3U, PLS i HLS bez dodatkowych kodeków.

Sterowanie odtwarzaniem:
• Uruchomienie: wybierz stację i naciśnij Enter, kliknij ją dwukrotnie lub użyj przycisku Odtwarzaj.
• Pauza / Wznów: przycisk na pasku odtwarzacza lub Ctrl+P.
• Zatrzymaj: przycisk Zatrzymaj lub Ctrl+S.
• Następna / Poprzednia stacja: przyciski odtwarzacza lub Ctrl+Prawo / Ctrl+Lewo.
• Losowa stacja: przycisk w górnym pasku lub Ctrl+L.
• Głośność: Ctrl+Góra (+5%), Ctrl+Dół (-5%), Ctrl+M (Wycisz) lub suwak głośności.
• Kopiuj adres URL strumienia: pasek narzędzi, menu kontekstowe (Shift+F10) lub Ctrl+Shift+C.

Nagrywanie audycji:
• Rozpocznij lub zatrzymaj nagrywanie skrótem Ctrl+Shift+R albo przyciskiem w odtwarzaczu. Obsługiwane formaty to MP3 (128, 192 lub 320 kbps) oraz AVI dla strumieni zawierających wideo. Plikami zarządzaj w karcie Nagrania (Ctrl+E).

Polecenia głosowe:
• Otwórz panel Polecenia głosowe w górnym pasku lub skrótem Ctrl+Shift+V. Dla ochrony prywatności mikrofon jest domyślnie wyłączony i nasłuchuje wyłącznie po ręcznym włączeniu.
"""
        },
        new()
        {
            Id = "favorites",
            Title = "6. Ulubione stacje i Moje stacje",
            Content = """
Ulubione stacje:
• Naciśnij Ctrl+D lub kliknij Dodaj/Usuń z ulubionych, aby zapisać wybraną stację.
• Porządkuj ulubione we własnych kategoriach (Nowa, Zmień nazwę, Usuń, Przenieś do kategorii).
• Zmieniaj kolejność stacji za pomocą przycisków Przenieś w górę i Przenieś w dół.

Moje stacje:
• Ręcznie dodawaj, edytuj i usuwaj własne adresy strumieni niezależnie od publicznej bazy.
• Użyj przycisku Testuj strumień (Test Stream), aby natychmiast sprawdzić, czy adres działa.
• Ulubione i Moje stacje są zawsze zachowywane podczas odświeżania bazy i aktualizacji programu.
"""
        },
        new()
        {
            Id = "mouse",
            Title = "7. Obsługa programu za pomocą myszy",
            Content = """
Dare World Radio zapewnia pełną i wygodną obsługę również za pomocą myszy:

• Karty nawigacji: kliknij dowolną z 18 sekcji na lewym pasku bocznym.
• Pojedyncze kliknięcie: zaznacza stację, kraj lub nagranie bez natychmiastowego uruchamiania.
• Podwójne kliknięcie: od razu odtwarza wybraną stację lub otwiera kontynent, kraj albo miasto.
• Menu kontekstowe (prawy przycisk myszy): pozwala odtworzyć stację, dodać ją do ulubionych, skopiować adres URL lub sprawdzić strumień.
• Przyciski i suwaki: korzystaj z przycisków na górnym i dolnym pasku oraz przeciągaj lub klikaj suwak głośności.
• Ustawienia: kliknij dowolną z 10 kart, zmień opcje w polach wyboru i listach rozwijanych, a następnie kliknij Zapisz zmiany lub Przywróć domyślne.
"""
        },
        new()
        {
            Id = "settings",
            Title = "8. Ustawienia programu (wszystkie 10 kart)",
            Content = """
Ustawienia obejmują 10 kart w stałej kolejności (nawigacja kliknięciem lub strzałkami Lewo/Prawo bez pomijania):
1. Ogólne: uruchamianie z systemem Windows, start zminimalizowany, pozycja okna i język interfejsu.
2. Odtwarzanie: domyślna głośność, automatyczne łączenie, ponowne łączenie, strumień zapasowy, metadane utworów i zachowanie przy zamykaniu.
3. Baza stacji: automatyczne odświeżanie, tylko aktywne stacje, ręczne odświeżanie, pobieranie nowych stacji, porządkowanie i pamięć podręczna.
4. Wygląd: 5 motywów (Jasny, Ciemny, Niebieski, Zielony, Wysoki kontrast), rozmiar czcionki i tryb wysokiego kontrastu.
5. Dostępność: komunikaty na żywo dla NVDA/JAWS (odtwarzanie, utwór, powiadomienia) oraz język poleceń głosowych.
6. Prywatność: włączanie/wyłączanie historii słuchania, czyszczenie historii i danych lokalnych.
7. Nagrywanie: folder nagrań, format (MP3/AVI) i przepływność MP3.
8. Aktualizacje: sprawdzanie przy starcie, bieżąca wersja, automatyczny instalator i pobieranie ręczne.
9. Pomoc: niniejszy dostępny podręcznik z możliwością pobrania w formacie TXT i PDF.
10. Skróty klawiszowe: przegląd, własne skróty, wykrywanie konfliktów i resetowanie.

Przycisk Zapisz zmiany zapisuje konfigurację i automatycznie zamyka Ustawienia. Przycisk Przywróć domyślne przywraca ustawienia fabryczne.
"""
        },
        new()
        {
            Id = "languages",
            Title = "9. Zmiana języka aplikacji",
            Content = """
Dare World Radio obsługuje 17 języków interfejsu:
serbski (łaciński i cyrylica), angielski, niemiecki, francuski, hiszpański, włoski, rosyjski, chorwacki, bośniacki, słoweński, macedoński, chiński uproszczony, arabski (pełny układ od prawej do lewej RTL), japoński, portugalski, polski i turecki.

• Automatyczne wykrywanie języka systemu Windows podczas instalacji od razu dobiera odpowiedni język początkowy.
• Natychmiastowa zmiana: otwórz Ustawienia → Ogólne i wybierz język z listy. Interfejs, etykiety dostępności i pomoc zmieniają się natychmiast bez utraty danych.
"""
        },
        new()
        {
            Id = "shortcuts",
            Title = "10. Skróty klawiszowe",
            Content = $"""
Aktualnie aktywne skróty:

{shortcutBlock}

Podstawowe klawisze nawigacji:
• F6: przełączanie fokusu między głównymi panelami (Nawigacja → Wyszukiwanie → Listy → Odtwarzacz).
• Enter: odtwarzanie zaznaczonej stacji lub otwarcie elementu.
• Backspace / Alt+Lewo: powrót do poprzedniego widoku lub poziomu.
• Escape: zamykanie okien dialogowych, menu i paneli.
• Shift+F10 lub klawisz Menu: otwarcie menu kontekstowego.

Każdy skrót można zmienić na 10. karcie Ustawień (Skróty klawiszowe) z automatycznym wykrywaniem konfliktów, natychmiastowym zapisem oraz opcją przywrócenia jednego lub wszystkich domyślnych skrótów.
"""
        },
        new()
        {
            Id = "updates",
            Title = "11. Sprawdzanie i automatyczne aktualizacje",
            Content = """
Aktualizacje można sprawdzić w Ustawienia → Aktualizacje, w karcie O programie lub skrótem Ctrl+U.

Jak działają automatyczne aktualizacje:
• W pełni automatycznie obsługują zarówno drobne poprawki, jak i duże nowe wersje.
• Weryfikują integralność pakietu sumą kontrolną SHA-256 przed instalacją.
• Automatyczna instalacja bez kreatora: bez wyboru języka, akceptacji licencji ani klikania „Dalej”.
• Automatyczne zamykanie i ponowne uruchamianie: program sam się zamyka, instaluje aktualizację i uruchamia ponownie.
• Okno potwierdzenia po aktualizacji informuje po restarcie o pomyślnym zakończeniu procesu.
• Automatyczne sprzątanie usuwa stare automatycznie pobrane pliki instalacyjne.
• Automatyczne wycofywanie (rollback): w razie błędu bezpiecznie przywracana jest poprzednia wersja przy pełnym zachowaniu danych użytkownika (ulubione, Moje stacje, ustawienia, skróty, nagrania i historia).
"""
        },
        new()
        {
            Id = "accessibility",
            Title = "12. Dostępność (NVDA / JAWS) i kontakt",
            Content = $"""
Dare World Radio został zaprojektowany z myślą o pełnej dostępności dla użytkowników NVDA, JAWS i Narratora Windows:
• Komunikaty na żywo: ogłaszają status odtwarzania, zmianę utworu, liczbę wyników wyszukiwania i powiadomienia bez zabierania fokusu.
• TabNavigation="Once": listy obsługują jednoetapowe przejście klawiszem Tab, dzięki czemu można szybko przemieszczać się między obszarami okna.
• Dostępna Pomoc i podręcznik do pobrania: w karcie Pomoc wybierz temat po lewej strzałkami Góra/Dół, a następnie naciśnij Tab, aby czytać treść wiersz po wierszu lub poleceniem Czytaj wszystko (NVDA+Dół / Insert+Dół). Pełny podręcznik można pobrać w formacie TXT lub PDF.

Autor: Darko Tadić
E-mail: {LicenseContentProvider.AuthorEmail}
Telegram: {LicenseContentProvider.AuthorTelegramUrl}
GitHub: {UpdateService.OfficialRepoUrl}
"""
        }
    ];

    private static List<HelpTopicItem> BuildTurkishSections(string shortcutBlock) =>
    [
        new()
        {
            Id = "overview",
            Title = "1. Dare World Radio'ya Giriş",
            Content = $"""
Dare World Radio {LicenseContentProvider.AppVersion}, Darko Tadić tarafından geliştirilen, dünyanın dört bir yanından internet radyo istasyonlarını dinlemenizi sağlayan ücretsiz ve reklamsız bir Windows uygulamasıdır.

Program 17 arayüz dilini destekler; klavye, fare ve NVDA, JAWS ile Windows Ekran Okuyucusu için eksiksiz erişilebilirlik sunar.

Ana pencere yapısı:
• Sol gezinme çubuğu: 18 gezinme sekmesine doğrudan erişim.
• Üst çubuk: Geri düğmesi, Sesli Komutlar, Rastgele İstasyon, Radyo Veritabanını Yenile ve her zaman erişilebilir arama kutusu.
• Orta alan: kıta, ülke, şehir, tür, kategori, istasyon, kayıt veya geçmiş listeleri.
• Alt oynatıcı çubuğu: etkin istasyon adı, canlı şarkı ve sanatçı bilgisi, bağlantı durumu, süre sayacı, oynatma, kayıt, favori ve ses düzeyi kontrolleri.

Ana paneller arasında (Gezinme → Arama → Listeler → Oynatıcı) hızlıca odak değiştirmek için F6 tuşuna basın.
"""
        },
        new()
        {
            Id = "navigation",
            Title = "2. Gezinme ve Tüm 18 Sekme",
            Content = """
Sol gezinme çubuğu sabit sırayla 18 sekme içerir:
1. Ana Sayfa: veritabanı istatistikleri ve hızlı listeler (Popüler, Son Dinlenenler ve Favoriler).
2. Tüm İstasyonlar: çoklu filtreler ve sayfalama ile tam liste.
3. Ülkeler: istasyon sayılarıyla birlikte ülke dizini.
4. Kıtalar: kıta ve ülkeye göre hiyerarşik gezinme.
5. Şehirler: şehre göre doğrudan istasyon seçimi.
6. Müzik Türleri: müzik türüne göre hızlı filtreleme.
7. Diller: yayın diline göre gruplanmış istasyonlar.
8. Kategoriler: Ulusal, Yerel, Haber, Müzik, Spor ve Eğlence kategorileri.
9. Popüler: tam filtrelerle en çok dinlenen istasyonlar.
10. Favoriler: özel kategoriler ve sıralama desteğiyle kaydettiğiniz istasyonlar.
11. Son Dinlenenler: son çalınan istasyonlara hızlı erişim.
12. İstasyonlarım: elle eklediğiniz özel yayın adresleri.
13. Kayıtlar: kaydedilen yayınları yönetme ve dinleme.
14. Geçmiş: kronolojik dinleme geçmişi.
15. Ayarlar: 10 ayar sekmesine erişim.
16. Geliştirmeyi Destekle: projeye destek bilgileri.
17. Hakkında: sürüm bilgisi, geliştirici ve güncelleme denetimi.
18. Lisans: lisans koşulları ve yasal bildirimler.

Program açıldığında klavye odağı otomatik olarak ilk sekmeye (Ana Sayfa) yerleştirilir; böylece Yukarı ve Aşağı ok tuşlarıyla hemen gezinmeye başlayabilirsiniz. Ayrıca program listelerdeki imleç konumunu yerel olarak hatırlar ve geri döndüğünüzde kaldığınız yerden devam etmenizi sağlar.
"""
        },
        new()
        {
            Id = "search",
            Title = "3. Radyo İstasyonlarını Arama ve Filtreleme",
            Content = """
Üst kısımdaki arama kutusuna her sekmeden erişilebilir.

Nasıl arama yapılır:
1. Arama kutusuna odaklanmak için Ctrl+F tuşlarına basın (veya kutuya tıklayın).
2. Soldaki açılır listeden arama kapsamını seçin: Tümü (ad, ülke, tür), İstasyon Adı, Ülke, Şehir veya Tür.
3. Aramak istediğiniz ifadeyi yazıp Enter tuşuna veya Ara düğmesine basın. Arama Latin ve Kiril alfabelerini ve aksan/işaret duyarsız eşleşmeyi destekler. Odak otomatik olarak sonuç listesine geçer ve ekran okuyucu bulunan istasyon sayısını seslendirir.

Gelişmiş filtreler (Tüm İstasyonlar ve Popüler sekmelerinde):
• Kıta, Ülke, Şehir, Tür, Dil ve Kategori için birlikte kullanılabilen çoklu filtreler.
• Yalnızca çalışan yayınları göstermek için «Yalnızca etkin istasyonlar» onay kutusu.
• Popülerliğe, ada, dinleyici sayısına veya yeni eklenenlere göre sıralama.
• Sayfa başına istasyon sayısı (100, 250, 500 veya 1000) ve Önceki / Sonraki Sayfa düğmeleri.
• Tüm aktif filtreleri ve arama metnini sıfırlayan Filtreleri Temizle düğmesi.
"""
        },
        new()
        {
            Id = "geography",
            Title = "4. Kıta, Ülke ve Şehir Seçimi",
            Content = """
İstasyonlar Radio Browser API üzerinden alınır ve çok hızlı yükleme ile akıcı gezinme için yerel SQLite önbelleğinde saklanır.

Coğrafi gezinme:
• Kıtalar: önce bir kıta seçin (Avrupa, Asya, Afrika, Kuzey Amerika, Güney Amerika, Okyanusya), ardından ülkeyi ve son olarak istasyonu seçin.
• Ülkeler: herhangi bir ülkeyi seçerek o ülkenin tüm istasyonlarını hemen açın.
• Şehirler: istasyonları doğrudan şehre göre listeleyin.

Klavyede listeyi gezmek için Yukarı/Aşağı oklarını, bir alt düzeye girmek için Enter veya Sağ Ok tuşunu, önceki ekrana dönmek için Backspace, Sol Ok veya Alt+Sol tuşlarını kullanın.
"""
        },
        new()
        {
            Id = "playback",
            Title = "5. Oynatma, Kayıt ve Sesli Komutlar",
            Content = """
Oynatma, yerleşik LibVLC ses motoru ile çalışır ve harici kodek gerekmeden MP3, AAC, AAC+, OGG, OPUS, FLAC, WAV, M3U, PLS ve HLS yayınlarını doğrudan destekler.

Oynatma kontrolleri:
• Başlatma: bir istasyon seçip Enter tuşuna basın, çift tıklayın veya Oynat düğmesini kullanın.
• Duraklat / Devam Et: oynatıcı düğmesi veya Ctrl+P.
• Durdur: Durdur düğmesi veya Ctrl+S.
• Sonraki / Önceki istasyon: oynatıcı düğmeleri veya Ctrl+Sağ / Ctrl+Sol.
• Rastgele istasyon: üst çubuktaki düğme veya Ctrl+L.
• Ses düzeyi: Ctrl+Yukarı (+%5), Ctrl+Aşağı (-%5), Ctrl+M (Sesi Kapat/Aç) veya ses kaydırıcısı.
• Yayın URL'sini Kopyala: araç çubuğu, bağlam menüsü (Shift+F10) veya Ctrl+Shift+C.

Yayın kaydı:
• Ctrl+Shift+R veya oynatıcıdaki düğmeyle kaydı başlatıp durdurun. MP3 (128, 192 veya 320 kbps) ve video içeren yayınlar için AVI formatı desteklenir. Kayıtlarınızı Kayıtlar (Ctrl+E) sekmesinden yönetin.

Sesli komutlar:
• Üst çubuktan veya Ctrl+Shift+V ile Sesli Komutlar panelini açın. Gizlilik gereği mikrofon varsayılan olarak kapalıdır ve yalnızca siz başlattığınızda dinler.
"""
        },
        new()
        {
            Id = "favorites",
            Title = "6. Favori İstasyonlar ve İstasyonlarım",
            Content = """
Favori istasyonlar:
• Bir istasyonu favorilere eklemek veya çıkarmak için Ctrl+D tuşlarına basın ya da Favori düğmesini kullanın.
• Favorilerinizi özel kategoriler halinde düzenleyin (Yeni, Yeniden Adlandır, Sil, Kategoriye Taşı).
• Yukarı Taşı ve Aşağı Taşı düğmeleriyle sırayı istediğiniz gibi değiştirin.

İstasyonlarım:
• Genel veritabanından bağımsız olarak kendi özel radyo URL'lerinizi elle ekleyin, düzenleyin ve silin.
• Bağlantının çalıştığını anında doğrulamak için Yayını Test Et (Test Stream) düğmesini kullanın.
• Veritabanı yenilendiğinde veya program güncellendiğinde favorileriniz ve İstasyonlarım her zaman korunur.
"""
        },
        new()
        {
            Id = "mouse",
            Title = "7. Programı Fare ile Kullanma",
            Content = """
Dare World Radio, klavyenin yanı sıra fare ile de son derece rahat kullanılır:

• Gezinme sekmeleri: sol kenar çubuğundaki 18 sekmeden herhangi birine tıklayın.
• Tek tıklama: oynatmayı başlatmadan bir istasyonu, ülkeyi veya kaydı seçer.
• Çift tıklama: seçilen istasyonu anında oynatır veya bir kıta, ülke ya da şehri açar.
• Sağ tıklama (bağlam menüsü): istasyonu oynatma, favorilere ekleme, URL kopyalama veya yayını test etme seçeneklerini açar.
• Düğmeler ve kaydırıcılar: üst ve alt çubuktaki düğmeleri kullanın, ses kaydırıcısını sürükleyin veya tıklayın.
• Ayarlar: 10 sekmeden birine tıklayın, seçenekleri düzenleyin ve Değişiklikleri Kaydet veya Varsayılanları Geri Yükle düğmesine basın.
"""
        },
        new()
        {
            Id = "settings",
            Title = "8. Program Ayarları (Tüm 10 Sekme)",
            Content = """
Ayarlar penceresi sabit sırayla 10 sekme içerir (tıklayarak veya Sol/Sağ oklarla atlamadan gezinilebilir):
1. Genel: Windows ile başlatma, simge durumunda başlatma, pencere boyutu ve arayüz dili.
2. Oynatma: varsayılan ses düzeyi, otomatik bağlanma, yeniden bağlanma, yedek yayın, şarkı meta verileri ve kapatma davranışı.
3. Radyo Veritabanı: otomatik yenileme, yalnızca etkin istasyonlar, elle yenileme, yeni istasyon yükleme, temizlik ve önbellek.
4. Görünüm: 5 tema (Açık, Koyu, Mavi, Yeşil, Yüksek Kontrast), yazı tipi boyutu ve yüksek kontrast seçeneği.
5. Erişilebilirlik: NVDA/JAWS için canlı oynatma, şarkı ve bildirim duyuruları ile sesli komut dili.
6. Gizlilik: dinleme geçmişini açma/kapatma, geçmişi ve yerel verileri temizleme.
7. Kayıt: kayıt klasörü, format (MP3/AVI) ve MP3 bit hızı.
8. Güncellemeler: başlangıçta denetim, mevcut sürüm, otomatik yükleyici ve elle indirme.
9. Yardım: bu erişilebilir kılavuz ve TXT/PDF indirilebilir kullanıcı el kitabı.
10. Klavye Kısayolları: görüntüleme, özelleştirme, çakışma denetimi ve sıfırlama.

Değişiklikleri Kaydet düğmesi tüm ayarları kaydeder ve Ayarlar bölümünü otomatik olarak kapatır. Varsayılanları Geri Yükle düğmesi tüm seçenekleri fabrika ayarlarına döndürür.
"""
        },
        new()
        {
            Id = "languages",
            Title = "9. Uygulama Dilini Değiştirme",
            Content = """
Dare World Radio 17 arayüz dilini destekler:
Sırpça (Latin ve Kiril), İngilizce, Almanca, Fransızca, İspanyolca, İtalyanca, Rusça, Hırvatça, Boşnakça, Slovence, Makedonca, Basitleştirilmiş Çince, Arapça (tam sağdan sola RTL düzeni), Japonca, Portekizce, Lehçe ve Türkçe.

• Kurulum sırasında Windows işletim sistemi dili otomatik olarak algılanır ve uygun başlangıç dili ayarlanır.
• Anında geçiş: Ayarlar → Genel bölümünden istediğiniz dili seçin. Arayüz, erişilebilirlik etiketleri ve yardım metinleri veri kaybı olmadan anında güncellenir.
"""
        },
        new()
        {
            Id = "shortcuts",
            Title = "10. Klavye Kısayolları",
            Content = $"""
Şu anda etkin olan kısayollar:

{shortcutBlock}

Temel gezinme tuşları:
• F6: ana paneller arasında odak değiştirir (Gezinme → Arama → Listeler → Oynatıcı).
• Enter: seçili istasyonu oynatır veya öğeyi açar.
• Backspace / Alt+Sol: önceki ekrana veya düzeye döner.
• Escape: açık iletişim kutularını, menüleri veya panelleri kapatır.
• Shift+F10 veya Menü tuşu: seçili öğenin bağlam menüsünü açar.

Ayarlar → 10. sekme (Klavye Kısayolları) üzerinden herhangi bir kısayolu özelleştirebilirsiniz. Çakışmalar otomatik olarak algılanır, geçerli değişiklikler anında kaydedilir ve tek tek veya tümünü sıfırlayabilirsiniz.
"""
        },
        new()
        {
            Id = "updates",
            Title = "11. Güncelleme Denetimi ve Otomatik Güncellemeler",
            Content = """
Güncellemeleri Ayarlar → Güncellemeler, Hakkında sekmesi veya Ctrl+U kısayoluyla denetleyebilirsiniz.

Otomatik güncelleme nasıl çalışır:
• Hem küçük güncellemeleri hem de büyük yeni sürümleri tamamen otomatik olarak destekler.
• Kurulumdan önce indirilen paketi SHA-256 sağlama toplamıyla doğrular.
• Sihirbazsız otomatik kurulum: dil seçimi, lisans onayı veya «İleri» düğmeleri gerektirmez.
• Otomatik kapanma ve yeniden başlatma: program kendiliğinden kapanır, yeni sürümü kurar ve otomatik olarak yeniden açılır.
• Güncelleme sonrası tamamlama iletişim kutusu, yeni sürüm açıldığında işlemin başarıyla tamamlandığını doğrular.
• Otomatik temizleme, önceden otomatik indirilen eski kurulum dosyalarını siler.
• Otomatik geri alma (rollback): bir hata oluşursa önceki sürüm güvenle geri yüklenir ve tüm kullanıcı verileriniz (favoriler, İstasyonlarım, ayarlar, kısayollar, kayıtlar ve geçmiş) eksiksiz korunur.
"""
        },
        new()
        {
            Id = "accessibility",
            Title = "12. Erişilebilirlik (NVDA / JAWS) ve İletişim",
            Content = $"""
Dare World Radio, NVDA, JAWS ve Windows Ekran Okuyucusu ile eksiksiz uyum için tasarlanmıştır:
• Canlı duyurular: klavye odağını çalmadan oynatma durumu, şarkı değişiklikleri, arama sonuç sayısı ve bildirimleri duyurur.
• TabNavigation="Once": listeler tek adımlı Tab gezinmesi kullanır; böylece öğeler arasında takılmadan bölgeler arasında hızlıca geçiş yapabilirsiniz.
• Erişilebilir Yardım ve indirilebilir kılavuz: Yardım sekmesinde soldaki listeden Yukarı/Aşağı oklarıyla bir konu seçip Tab tuşuna basarak metni satır satır veya Tümünü Oku (NVDA+Aşağı / Insert+Aşağı) komutuyla okuyabilirsiniz. Tam kılavuzu TXT veya PDF formatında da indirebilirsiniz.

Geliştirici: Darko Tadić
E-posta: {LicenseContentProvider.AuthorEmail}
Telegram: {LicenseContentProvider.AuthorTelegramUrl}
GitHub: {UpdateService.OfficialRepoUrl}
"""
        }
    ];

    private static List<HelpTopicItem> BuildChineseSimplifiedSections(string shortcutBlock) =>
    [
        new()
        {
            Id = "overview",
            Title = "1. Dare World Radio 简介",
            Content = $"""
Dare World Radio {LicenseContentProvider.AppVersion} 是由 Darko Tadić 开发的免费、无广告 Windows 网络收音机播放器，可让您轻松收听来自世界各地的广播电台。

本程序支持 17 种界面语言，全面兼容键盘操作、鼠标操作以及 NVDA、JAWS 和 Windows 讲述人等屏幕阅读器。

主窗口布局：
• 左侧导航栏：快速访问全部 18 个导航标签页。
• 顶部栏：包含返回按钮、语音命令、随机电台、刷新电台数据库以及随时可用的搜索框。
• 中央区域：显示大洲、国家/地区、城市、音乐流派、分类、电台列表、录音或收听历史。
• 底部播放器栏：显示当前电台名称、实时歌曲与艺人信息、连接状态、播放计时、播放/录音/收藏控制及音量控制。

按 F6 可在主要区域之间快速切换焦点（导航 → 搜索 → 列表 → 播放器）。
"""
        },
        new()
        {
            Id = "navigation",
            Title = "2. 导航与全部 18 个标签页",
            Content = """
左侧导航栏按固定顺序提供 18 个标签页：
1. 主页：显示数据库统计和快速列表（热门、最近播放、收藏）。
2. 所有电台：带多条件筛选和分页功能的完整电台列表。
3. 国家/地区：按国家/地区浏览并显示各地区电台数量。
4. 大洲：按大洲 → 国家/地区的层级浏览。
5. 城市：直接按城市筛选电台。
6. 音乐流派：按音乐风格快速筛选。
7. 语言：按广播语言分组浏览电台。
8. 分类：国家级、地方台、新闻、音乐、体育和娱乐分类。
9. 热门：支持完整筛选的热门电台排行。
10. 收藏：您保存的电台，支持自定义分类和调整顺序。
11. 最近播放：快速回到最近收听过的电台。
12. 我的电台：手动添加的自定义直播流。
13. 录音：管理和回放已保存的录音文件。
14. 历史记录：按时间顺序记录的收听历史。
15. 设置：进入全部 10 个设置标签页。
16. 支持开发：了解支持项目的方式。
17. 关于：查看当前版本、作者信息并检查更新。
18. 许可证：软件许可协议与法律声明。

程序启动时，键盘焦点会自动定位在第一个标签页（主页），便于立即使用上下方向键导航。同时，程序会在本地记住列表中的光标位置，返回某个区域时可从上次停留的位置继续。
"""
        },
        new()
        {
            Id = "search",
            Title = "3. 搜索与筛选广播电台",
            Content = """
窗口顶部的搜索框可在任意标签页中随时使用。

搜索方法：
1. 按 Ctrl+F（或点击搜索框）将焦点定位到搜索栏。
2. 在左侧下拉列表中选择搜索范围：全部（名称、国家/地区、流派）、电台名称、国家/地区、城市或流派。
3. 输入关键词并按 Enter 或点击搜索按钮。搜索支持拉丁字母、西里尔字母及忽略重音符号匹配。焦点会自动移动到结果列表，屏幕阅读器会播报找到的电台数量。

高级筛选（在“所有电台”和“热门”页面）：
• 支持组合筛选大洲、国家/地区、城市、流派、语言和分类。
• 勾选“仅显示有效电台”可只显示正常可用的流媒体。
• 支持按热门度、名称、听众数或最近添加排序。
• 支持每页显示数量切换（100、250、500 或 1000）及上一页/下一页翻页。
• 点击“清除筛选”可一键重置搜索关键词和所有筛选条件。
"""
        },
        new()
        {
            Id = "geography",
            Title = "4. 按大洲、国家/地区和城市浏览",
            Content = """
电台数据来自 Radio Browser API，并缓存在本地 SQLite 数据库中，确保加载迅速、浏览流畅。

地理浏览方式：
• 大洲：先选择大洲（欧洲、亚洲、非洲、北美洲、南美洲、大洋洲），再选择国家/地区，最后选择电台。
• 国家/地区：直接选择国家/地区以打开其全部电台。
• 城市：直接按城市查找当地电台。

使用键盘时，按上下方向键浏览，按 Enter 或右方向键进入下一级，按 Backspace、左方向键或 Alt+左方向键返回上一级并保留原光标位置。
"""
        },
        new()
        {
            Id = "playback",
            Title = "5. 播放、录音与语音命令",
            Content = """
播放器内置 LibVLC 音频引擎，无需安装额外解码器即可直接播放 MP3、AAC、AAC+、OGG、OPUS、FLAC、WAV、M3U、PLS 和 HLS 流。

播放控制：
• 开始播放：选中电台后按 Enter、双击电台或点击播放按钮。
• 暂停 / 继续：点击播放器按钮或按 Ctrl+P。
• 停止：点击停止按钮或按 Ctrl+S。
• 下一台 / 上一台：点击播放器按钮或按 Ctrl+右方向键 / Ctrl+左方向键。
• 随机电台：点击顶部按钮或按 Ctrl+L。
• 音量调节：Ctrl+上方向键（+5%）、Ctrl+下方向键（-5%）、Ctrl+M（静音）或拖动音量滑块。
• 复制流 URL：通过工具栏按钮、右键菜单（Shift+F10）或 Ctrl+Shift+C 复制。

节目录音：
• 按 Ctrl+Shift+R 或点击播放器录音按钮即可开始/停止录音。支持 MP3（128、192 或 320 kbps）以及包含视频时的 AVI 格式。可在“录音”标签页（Ctrl+E）中管理文件。

语音命令：
• 点击顶部按钮或按 Ctrl+Shift+V 打开语音命令面板。为保护隐私，麦克风默认关闭，仅在您主动开启监听时工作。
"""
        },
        new()
        {
            Id = "favorites",
            Title = "6. 收藏电台与我的电台",
            Content = """
收藏电台：
• 按 Ctrl+D 或点击添加/取消收藏按钮即可保存电台。
• 支持使用自定义分类整理收藏（新建、重命名、删除、移动到分类）。
• 使用上移和下移按钮自由调整收藏顺序。

我的电台：
• 独立于公共数据库，手动添加、编辑和删除您的自定义电台流地址。
• 使用“测试流”（Test Stream）按钮即时检测链接是否可正常连接。
• 刷新电台数据库或升级程序时，您的收藏与“我的电台”始终完整保留。
"""
        },
        new()
        {
            Id = "mouse",
            Title = "7. 使用鼠标操作程序",
            Content = """
除了完整的键盘控制，Dare World Radio 同样提供直观流畅的鼠标操作体验：

• 导航标签页：单击左侧边栏中的任意 18 个标签页即可切换。
• 单击选择：单击电台、国家/地区或录音即可选中而不立即播放。
• 双击操作：双击电台立即开始播放，双击大洲、国家/地区或城市即可进入列表。
• 右键上下文菜单：在电台上点击右键可快速播放、收藏、复制流地址或检测可用性。
• 按钮与滑块：通过顶部与底部按钮控制播放和录音，拖动或点击音量滑块精确调节音量。
• 设置界面：点击任意 10 个设置标签页，使用复选框和下拉框调整选项，然后点击“保存更改”或“恢复默认”。
"""
        },
        new()
        {
            Id = "settings",
            Title = "8. 程序设置（全部 10 个标签页）",
            Content = """
设置界面按固定顺序包含 10 个标签页（可点击或使用左右方向键依次切换，不跳项）：
1. 常规：随 Windows 启动、最小化启动、窗口位置以及界面语言。
2. 播放：默认音量、自动连接、自动重连、备用流切换、歌曲元数据及关闭行为。
3. 电台数据库：自动刷新间隔、仅有效电台、手动刷新、加载新电台、去重清理与缓存。
4. 外观：5 套主题（浅色、深色、蓝色、绿色、高对比度）、字体大小与高对比度开关。
5. 无障碍：NVDA/JAWS 实时播报（播放状态、歌曲变化、通知）及语音命令语言。
6. 隐私：启用/停用收听历史、清空历史和清理本地数据。
7. 录音：录音保存文件夹、格式（MP3/AVI）和 MP3 比特率。
8. 更新：启动时检查更新、当前版本、自动更新安装程序与手动下载。
9. 帮助：完整的无障碍使用指南，支持导出 TXT 与 PDF 手册。
10. 键盘快捷键：查看、自定义快捷键、自动冲突检测与重置。

点击“保存更改”会保存所有设置并自动关闭设置页面；点击“恢复默认”会将所有选项还原为出厂默认值。
"""
        },
        new()
        {
            Id = "languages",
            Title = "9. 更改应用程序语言",
            Content = """
Dare World Radio 支持 17 种界面语言：
塞尔维亚语（拉丁文和西里尔文）、英语、德语、法语、西班牙语、意大利语、俄语、克罗地亚语、波斯尼亚语、斯洛文尼亚语、马其顿语、简体中文、阿拉伯语（完整从右到左 RTL 布局）、日语、葡萄牙语、波兰语和土耳其语。

• 安装时自动检测 Windows 系统语言，首次运行即自动匹配最合适的界面语言。
• 即时切换：打开 设置 → 常规，在语言列表中选择所需语言。界面文字、无障碍标签和帮助内容会立即更新，不会丢失任何收藏或设置。
"""
        },
        new()
        {
            Id = "shortcuts",
            Title = "10. 键盘快捷键",
            Content = $"""
当前已启用的快捷键：

{shortcutBlock}

常用导航键：
• F6：在主要区域之间切换焦点（导航 → 搜索 → 列表 → 播放器）。
• Enter：播放选中电台或打开当前条目。
• Backspace / Alt+左方向键：返回上一级视图。
• Escape：关闭当前对话框、菜单或面板。
• Shift+F10 或菜单键：打开选中项的上下文菜单。

您可以在设置的第 10 个标签页（键盘快捷键）中自定义任意快捷键。程序会自动检测冲突、即时保存有效更改，并支持重置单个或全部快捷键。
"""
        },
        new()
        {
            Id = "updates",
            Title = "11. 检查更新与自动更新说明",
            Content = """
您可以在 设置 → 更新、“关于”标签页或按 Ctrl+U 检查新版本。

自动更新机制说明：
• 全面自动支持小型更新和大型新版本升级。
• 安装前对下载的安装包执行 SHA-256 校验和验证。
• 无向导自动安装：无需选择语言、点击许可协议或“下一步”按钮。
• 自动关闭并重启：程序自动关闭、静默完成安装并自动重新启动进入新版本。
• 更新完成后弹出确认对话框，告知升级已成功完成。
• 自动清理旧版本自动下载的安装包文件，释放磁盘空间。
• 自动回滚机制：若安装过程发生错误，系统将安全回滚至旧版本，并始终完整保留您的用户数据（收藏、我的电台、设置、快捷键、录音和历史记录）。
"""
        },
        new()
        {
            Id = "accessibility",
            Title = "12. 屏幕阅读器无障碍（NVDA / JAWS）与联系方式",
            Content = $"""
Dare World Radio 针对 NVDA、JAWS 和 Windows 讲述人进行了深度无障碍优化：
• 实时朗读播报：在不抢占键盘焦点的前提下，自动播报播放状态、歌曲更换、搜索结果数量与系统提示。
• TabNavigation="Once"：列表采用单步 Tab 导航机制，可快速在不同功能区之间跳转而不会陷入逐行遍历。
• 无障碍帮助与可下载手册：在“帮助”标签页中，用上下方向键在左侧选择主题，按 Tab 即可逐行阅读或使用全文朗读（NVDA+下方向键 / Insert+下方向键），并可直接下载 TXT 或 PDF 格式完整用户手册。

作者：Darko Tadić
电子邮箱：{LicenseContentProvider.AuthorEmail}
Telegram：{LicenseContentProvider.AuthorTelegramUrl}
GitHub：{UpdateService.OfficialRepoUrl}
"""
        }
    ];

    private static List<HelpTopicItem> BuildArabicSections(string shortcutBlock) =>
    [
        new()
        {
            Id = "overview",
            Title = "1. مقدمة عن برنامج Dare World Radio",
            Content = $"""
برنامج Dare World Radio {LicenseContentProvider.AppVersion} هو مشغّل راديو إنترنت مجاني وخالٍ تماماً من الإعلانات لنظام Windows، من تطوير داركو تاديتش (Darko Tadić)، يتيح لك الاستماع إلى محطات الراديو من جميع أنحاء العالم بسهولة وسرعة.

يدعم البرنامج 17 لغة للواجهة، مع توافق كامل للعمل عبر لوحة المفاتيح والفأرة وقارئات الشاشة NVDA وJAWS وWindows Narrator.

أجزاء النافذة الرئيسية:
• شريط التنقل الجانبي: يضم جميع التبويبات الـ 18 للتنقل السريع داخل البرنامج.
• الشريط العلوي: يحتوي على زر الرجوع، الأوامر الصوتية، محطة عشوائية، تحديث قاعدة البيانات، ومربع البحث المتاح دائماً.
• المنطقة الوسطى: تعرض قوائم القارات والدول والمدن والأنواع الموسيقية والفئات والمحطات والتسجيلات أو السجل.
• شريط المشغّل السفلي: يعرض اسم المحطة النشطة، الأغنية والفنان مباشرة، حالة الاتصال، مدة التشغيل، وأزرار التشغيل والتسجيل والمفضلة ومستوى الصوت.

اضغط F6 في أي وقت لنقل التركيز بسرعة بين المناطق الرئيسية (التنقل ← البحث ← القوائم ← المشغّل).
"""
        },
        new()
        {
            Id = "navigation",
            Title = "2. التنقل وجميع التبويبات الـ 18",
            Content = """
يحتوي شريط التنقل على 18 تبويباً بترتيب ثابت:
1. الرئيسية: إحصائيات قاعدة البيانات وقوائم سريعة (الشائعة، المستمع إليها مؤخراً، المفضلة).
2. جميع المحطات: الدليل الكامل مع الفلاتر المتعددة وترقيم الصفحات.
3. الدول: قائمة الدول مع عدد المحطات المتوفرة في كل دولة.
4. القارات: التصفح الهرمي حسب القارة ثم الدولة.
5. المدن: اختيار المحطات مباشرة حسب المدينة.
6. الأنواع الموسيقية: تصفية سريعة حسب النمط الموسيقي.
7. اللغات: تجميع المحطات حسب لغة البث.
8. الفئات: وطنية، محلية، أخبار، موسيقى، رياضة، وترفيه.
9. الشائعة: أكثر المحطات استماعاً مع كافة الفلاتر.
10. المفضلة: محطاتك المحفوظة مع فئات مخصصة وإمكانية إعادة الترتيب.
11. المستمع إليها مؤخراً: وصول سريع إلى آخر المحطات التي تم تشغيلها.
12. محطاتي: روابط البث الخاصة بك المضافة يدوياً.
13. التسجيلات: إدارة وتشغيل الملفات المسجلة.
14. السجل: سجل زمني كامل للاستماع.
15. الإعدادات: الوصول إلى جميع تبويبات الإعدادات الـ 10.
16. دعم التطوير: معلومات حول دعم المشروع.
17. حول البرنامج: الإصدار الحالي، المؤلف، والتحقق من التحديثات.
18. الترخيص: شروط الترخيص والإشعارات القانونية.

عند تشغيل البرنامج، يوضع تركيز لوحة المفاتيح تلقائياً على التبويب الأول (الرئيسية) لتتمكن من التنقل فوراً باستخدام سهمي الأعلى والأسفل. كما يحفظ البرنامج محلياً موضع المؤشر في القوائم بحيث تعود إلى النقطة نفسها تماماً عند الرجوع.
"""
        },
        new()
        {
            Id = "search",
            Title = "3. البحث وتصفية محطات الراديو",
            Content = """
يتوفر مربع البحث في أعلى النافذة من داخل أي قسم في البرنامج.

طريقة البحث:
1. اضغط Ctrl+F (أو انقر على مربع البحث) للتركيز على حقل البحث.
2. اختر نطاق البحث من القائمة المجاورة: الكل (الاسم، الدولة، النوع)، اسم المحطة، الدولة، المدينة، أو النوع.
3. اكتب كلمة البحث واضغط Enter أو زر بحث. يدعم البحث الأحرف اللاتينية والسيريلية والمطابقة دون علامات تشكيل. ينتقل التركيز تلقائياً إلى قائمة النتائج ويعلن قارئ الشاشة عدد المحطات التي تم العثور عليها.

الفلاتر المتقدمة (في قسمي جميع المحطات والشائعة):
• فلاتر متعددة قابلة للدمج حسب القارة والدولة والمدينة والنوع واللغة والفئة.
• خيار «المحطات النشطة فقط» لعرض روابط البث العاملة فقط.
• الفرز حسب الشعبية أو الاسم أو عدد المستمعين أو المضافة حديثاً.
• ترقيم الصفحات (100 أو 250 أو 500 أو 1000 محطة في الصفحة) مع أزرار الصفحة السابقة والتالية.
• زر مسح الفلاتر لإعادة تعيين نص البحث وكافة الفلاتر النشطة.
"""
        },
        new()
        {
            Id = "geography",
            Title = "4. اختيار القارة والدولة والمدينة",
            Content = """
يتم جلب المحطات من Radio Browser API وتخزينها محلياً في قاعدة بيانات SQLite مؤقتة لتوفير تحميل فائق السرعة وتصفح سلس.

التصفح الجغرافي:
• القارات: اختر القارة أولاً (أوروبا، آسيا، أفريقيا، أمريكا الشمالية، أمريكا الجنوبية، أوقيانوسيا)، ثم الدولة، ثم المحطة.
• الدول: اختر أي دولة لفتح جميع محطاتها مباشرة.
• المدن: استعرض المحطات حسب المدينة مباشرة.

عبر لوحة المفاتيح، استخدم سهمي الأعلى/الأسفل للتنقل، وEnter أو السهم للدخول إلى المستوى التالي، وBackspace أو Alt+Left للرجوع مع الاحتفاظ بموضع المؤشر.
"""
        },
        new()
        {
            Id = "playback",
            Title = "5. التشغيل والتسجيل والأوامر الصوتية",
            Content = """
يعتمد التشغيل على محرك الصوت المدمج LibVLC الذي يدعم مباشرة بث MP3 وAAC وAAC+ وOGG وOPUS وFLAC وWAV وM3U وPLS وHLS دون الحاجة لتثبيت حزم خارجية.

عناصر التحكم بالتشغيل:
• بدء التشغيل: حدد محطة واضغط Enter أو انقر عليها نقراً مزدوجاً أو اضغط زر التشغيل.
• إيقاف مؤقت / استئناف: من شريط المشغّل أو عبر Ctrl+P.
• إيقاف: زر الإيقاف أو Ctrl+S.
• المحطة التالية / السابقة: أزرار المشغّل أو Ctrl+Right / Ctrl+Left.
• محطة عشوائية: الزر في الشريط العلوي أو Ctrl+L.
• مستوى الصوت: Ctrl+Up (+5%)، Ctrl+Down (-5%)، Ctrl+M (كتم الصوت)، أو شريط التمرير.
• نسخ رابط البث: من شريط الأدوات أو القائمة المختصرة (Shift+F10) أو Ctrl+Shift+C.

التسجيل:
• ابدأ التسجيل أو أوقفه عبر Ctrl+Shift+R أو من المشغّل. يدعم صيغة MP3 (بمعدل 128 أو 192 أو 320 kbps) وصيغة AVI عند توفر الفيديو في البث، ويمكنك إدارة الملفات من تبويب التسجيلات (Ctrl+E).

الأوامر الصوتية:
• افتح لوحة الأوامر الصوتية من الشريط العلوي أو بالاختصار Ctrl+Shift+V. حفاظاً على الخصوصية، يكون الميكروفون مغلقاً افتراضياً ولا يستمع إلا عند تفعيله يدوياً.
"""
        },
        new()
        {
            Id = "favorites",
            Title = "6. المحطات المفضلة ومحطاتي",
            Content = """
المحطات المفضلة:
• اضغط Ctrl+D أو زر الإضافة/الإزالة من المفضلة لحفظ المحطة.
• نظّم مفضلتك داخل فئات مخصصة (إنشاء، إعادة تسمية، حذف، نقل إلى فئة).
• أعد ترتيب المحطات بحرية باستخدام زري التحريك لأعلى ولأسفل.

محطاتي:
• أضف وعدّل واحذف روابط البث الخاصة بك يدوياً بشكل مستقل عن قاعدة البيانات العامة.
• استخدم زر اختبار البث (Test Stream) للتحقق الفوري من عمل الرابط.
• يتم الحفاظ دائماً على المفضلة ومحطاتي عند تحديث قاعدة البيانات أو ترقية البرنامج.
"""
        },
        new()
        {
            Id = "mouse",
            Title = "7. استخدام البرنامج بالفأرة",
            Content = """
إلى جانب التحكم الكامل بلوحة المفاتيح، يوفر البرنامج تجربة سهلة وسلسة باستخدام الفأرة:

• تبويبات التنقل: انقر على أي من التبويبات الـ 18 في الشريط الجانبي.
• النقر المفرد: يحدد محطة أو دولة أو تسجيلاً دون بدء التشغيل الفوري.
• النقر المزدوج: يشغّل المحطة فوراً أو يفتح القارة أو الدولة أو المدينة.
• النقر بزر الفأرة الأيمن (القائمة المختصرة): يتيح التشغيل أو الإضافة للمفضلة أو نسخ رابط البث أو اختباره.
• الأزرار وأشرطة التمرير: استخدم أزرار الشريط العلوي والمشغّل السفلي واسحب أو انقر على شريط مستوى الصوت.
• الإعدادات: انقر على أي من التبويبات الـ 10، واضبط الخيارات، ثم اضغط حفظ التغييرات أو استعادة الافتراضيات.
"""
        },
        new()
        {
            Id = "settings",
            Title = "8. إعدادات البرنامج (جميع التبويبات الـ 10)",
            Content = """
تضم الإعدادات 10 تبويبات بترتيب ثابت (يمكن التنقل بينها بالنقر أو بالأسهم دون تخطي):
1. عام: التشغيل مع Windows، البدء مصغّراً، أبعاد النافذة، ولغة الواجهة.
2. التشغيل: مستوى الصوت الافتراضي، الاتصال التلقائي، إعادة الاتصال، البث البديل، بيانات الأغنية، وسلوك الإغلاق.
3. قاعدة بيانات الراديو: التحديث التلقائي، المحطات النشطة فقط، التحديث اليدوي، تحميل محطات جديدة، التنظيف، والذاكرة المؤقتة.
4. المظهر: 5 سمات (فاتح، داكن، أزرق، أخضر، تباين عالٍ)، حجم الخط، وخيار التباين العالي.
5. إمكانية الوصول: الإعلانات الفورية لقارئات NVDA وJAWS (التشغيل، الأغنية، الإشعارات) ولغة الأوامر الصوتية.
6. الخصوصية: تفعيل أو تعطيل سجل الاستماع، مسح السجل، ومسح البيانات المحلية.
7. التسجيل: مجلد التسجيلات، الصيغة (MP3/AVI)، ومعدل بت MP3.
8. التحديثات: الفحص عند البدء، الإصدار الحالي، المثبّت التلقائي، والتنزيل اليدوي.
9. المساعدة: هذا الدليل الميسّر وإمكانية تنزيله بصيغتي TXT وPDF.
10. اختصارات لوحة المفاتيح: عرض الاختصارات وتخصيصها وكشف التعارضات وإعادة التعيين.

يقوم زر حفظ التغييرات بحفظ الإعدادات وإغلاق نافذة الإعدادات تلقائياً، بينما يعيد زر استعادة الافتراضيات جميع الإعدادات إلى قيمها الأصلية.
"""
        },
        new()
        {
            Id = "languages",
            Title = "9. تغيير لغة التطبيق",
            Content = """
يدعم Dare World Radio عدد 17 لغة للواجهة:
الصربية (اللاتينية والسيريلية)، الإنجليزية، الألمانية، الفرنسية، الإسبانية، الإيطالية، الروسية، الكرواتية، البوسنية، السلوفينية، المقدونية، الصينية المبسطة، العربية (مع تخطيط كامل من اليمين إلى اليسار RTL)، اليابانية، البرتغالية، البولندية، والتركية.

• الكشف التلقائي عن لغة نظام Windows أثناء التثبيت يضبط اللغة المبدئية المناسبة تلقائياً.
• التبديل الفوري: انتقل إلى الإعدادات ← عام واختر اللغة المطلوبة، فتتحدث الواجهة وتسميات الوصول والمساعدة فوراً دون فقدان أي بيانات.
"""
        },
        new()
        {
            Id = "shortcuts",
            Title = "10. اختصارات لوحة المفاتيح",
            Content = $"""
الاختصارات النشطة حالياً:

{shortcutBlock}

مفاتيح التنقل الأساسية:
• F6: التبديل السريع للتركيز بين المناطق الرئيسية (التنقل ← البحث ← القوائم ← المشغّل).
• Enter: تشغيل المحطة المحددة أو فتح العنصر الحالي.
• Backspace / Alt+Left: الرجوع إلى العرض أو المستوى السابق.
• Escape: إغلاق النوافذ المنبثقة أو القوائم أو اللوحات المفتوحة.
• Shift+F10 أو مفتاح القائمة: فتح القائمة المختصرة للعنصر المحدد.

يمكنك تخصيص أي اختصار من التبويب العاشر في الإعدادات (اختصارات لوحة المفاتيح) مع الكشف التلقائي عن التعارضات والحفظ الفوري وخيار إعادة تعيين اختصار واحد أو جميع الاختصارات.
"""
        },
        new()
        {
            Id = "updates",
            Title = "11. التحقق من التحديثات والتحديث التلقائي",
            Content = """
يمكنك التحقق من وجود تحديثات عبر الإعدادات ← التحديثات، أو تبويب حول البرنامج، أو بالضغط على Ctrl+U.

آلية التحديث التلقائي:
• يدعم كلاً من التحديثات الصغيرة والإصدارات الرئيسية الجديدة تلقائياً بالكامل.
• يتحقق من سلامة الحزمة المنزّلة عبر بصمة SHA-256 قبل بدء التثبيت.
• تثبيت تلقائي بدون معالج تثبيت: لا توجد شاشات اختيار لغة أو اتفاقية ترخيص أو نقرات متتالية.
• إغلاق وإعادة تشغيل تلقائيان: يغلق البرنامج نفسه، ويثبّت الإصدار الجديد، ثم يعيد التشغيل تلقائياً.
• نافذة تأكيد بعد التحديث تظهر عقب إعادة التشغيل لتأكيد نجاح الترقية.
• تنظيف تلقائي لملفات المثبّت القديمة التي تم تنزيلها تلقائياً سابقاً.
• تراجع تلقائي آمن (Rollback): في حال حدوث أي خطأ يتم استرجاع الإصدار السابق تلقائياً مع الحفاظ التام على جميع بيانات المستخدم (المفضلة، محطاتي، الإعدادات، الاختصارات، التسجيلات، والسجل).
"""
        },
        new()
        {
            Id = "accessibility",
            Title = "12. إمكانية الوصول (NVDA / JAWS) والتواصل",
            Content = $"""
صُمم Dare World Radio ليمنح تجربة ميسّرة بالكامل لمستخدمي NVDA وJAWS وWindows Narrator:
• إعلانات مباشرة فورية لحالة التشغيل وتغيّر الأغنية وعدد نتائج البحث والتنبيهات دون سحب التركيز من لوحة المفاتيح.
• خاصية TabNavigation="Once" في القوائم للانتقال السريع بين المناطق بمفتاح Tab دون التوقف عند كل عنصر.
• مساعدة ميسّرة ودليل قابل للتنزيل: في تبويب المساعدة اختر موضوعاً من القائمة بالأسهم ثم اضغط Tab لقراءة النص سطراً بسطر أو عبر القراءة المستمرة (NVDA+Down / Insert+Down)، كما يمكنك تنزيل الدليل الكامل بصيغة TXT أو PDF.

المؤلف: Darko Tadić
البريد الإلكتروني: {LicenseContentProvider.AuthorEmail}
تيليجرام: {LicenseContentProvider.AuthorTelegramUrl}
GitHub: {UpdateService.OfficialRepoUrl}
"""
        }
    ];

    private static List<HelpTopicItem> BuildJapaneseSections(string shortcutBlock) =>
    [
        new()
        {
            Id = "overview",
            Title = "1. Dare World Radio の概要",
            Content = $"""
Dare World Radio {LicenseContentProvider.AppVersion} は、Darko Tadić によって開発された、無料・広告なしの Windows 向けインターネットラジオプレーヤーです。世界中のラジオ局を軽快かつ快適に聴取できます。

17 言語のインターフェースに対応し、キーボード操作、マウス操作、および NVDA・JAWS・Windows ナレーターなどのスクリーンリーダーを完全にサポートしています。

メインウィンドウの構成：
• 左ナビゲーションバー：全 18 個のナビゲーションタブへ直接アクセスできます。
• 上部バー：戻るボタン、音声コマンド、ランダム局再生、データベース更新、常時利用可能な検索バーを配置しています。
• 中央エリア：大陸、国、都市、音楽ジャンル、カテゴリ、ラジオ局一覧、録音、再生履歴などを表示します。
• 下部プレーヤーバー：再生中の局名、リアルタイムの曲名・アーティスト情報、接続状態、再生時間、再生・録音・お気に入り・音量コントロールを表示します。

F6 キーを押すと、主要エリア（ナビゲーション → 検索 → リスト → プレーヤー）間でフォーカスを素早く切り替えられます。
"""
        },
        new()
        {
            Id = "navigation",
            Title = "2. ナビゲーションと全 18 タブ",
            Content = """
左ナビゲーションバーには固定順で 18 個のタブがあります：
1. ホーム：データベース統計とクイックリスト（人気、最近再生、お気に入り）。
2. すべての局：複数フィルターとページ送り機能を備えた全放送局リスト。
3. 国：放送局数付きの国別一覧。
4. 大陸：大陸 → 国の階層ブラウズ。
5. 都市：都市名から直接ラジオ局を選択。
6. 音楽ジャンル：ジャンル別に素早く絞り込み。
7. 言語：放送言語別に分類されたラジオ局。
8. カテゴリ：全国放送、ローカル、ニュース、音楽、スポーツ、エンターテインメント。
9. 人気：高度なフィルター付きの人気局一覧。
10. お気に入り：カスタムカテゴリや並べ替えに対応した保存済み局。
11. 最近再生：直近に聴いた局へ素早くアクセス。
12. マイステーション：手動で追加した独自ストリーム一覧。
13. 録音：保存した録音ファイルの管理・再生。
14. 履歴：時系列の聴取履歴。
15. 設定：全 10 個の設定タブへアクセス。
16. 開発を支援：プロジェクト支援のご案内。
17. このアプリについて：現在のバージョン、作者情報、更新確認。
18. ライセンス：ライセンス条項および法的表記。

起動時は最初のタブ（ホーム）にキーボードフォーカスが自動的に当たるため、すぐに上下矢印キーで移動できます。また、各リストのカーソル位置をローカルに記憶し、元の画面へ戻った際に続きから操作できます。
"""
        },
        new()
        {
            Id = "search",
            Title = "3. ラジオ局の検索とフィルタリング",
            Content = """
画面上部の検索バーはどのタブからでも利用できます。

検索手順：
1. Ctrl+F を押す（または検索欄をクリックする）と検索欄にフォーカスが移ります。
2. 左側のドロップダウンで検索範囲を選択します：すべて（局名・国・ジャンル）、局名、国、都市、ジャンル。
3. キーワードを入力して Enter または検索ボタンを押します。ラテン文字、キリル文字、発音区別符号なしの検索に対応しています。検索後は結果リストへ自動的にフォーカスが移動し、スクリーンリーダーが件数を読み上げます。

詳細フィルター（「すべての局」および「人気」タブ）：
• 大陸、国、都市、ジャンル、言語、カテゴリを組み合わせた複合フィルター。
• 正常なストリームのみを表示する「アクティブな局のみ」チェックボックス。
• 人気順、名前順、リスナー数順、新着順の並び替え。
• 1 ページあたりの表示件数（100 / 250 / 500 / 1000 件）と前へ／次へページ送り。
• 検索語と全フィルターを一括解除する「フィルターをクリア」ボタン。
"""
        },
        new()
        {
            Id = "geography",
            Title = "4. 大陸・国・都市からの選択",
            Content = """
ラジオ局データは Radio Browser API から取得され、ローカル SQLite データベースにキャッシュされるため、高速読み込みと軽快な操作を実現しています。

地域別ナビゲーション：
• 大陸：まず大陸（ヨーロッパ、アジア、アフリカ、北米、南米、オセアニア）を選び、次に国、最後にラジオ局を選びます。
• 国：国を選ぶとその国のラジオ局一覧がすぐに開きます。
• 都市：都市ごとにラジオ局を直接探せます。

キーボードでは上下矢印で移動、Enter または右矢印で下位階層へ進み、Backspace・左矢印・Alt+左矢印で元の位置を保ったまま戻れます。
"""
        },
        new()
        {
            Id = "playback",
            Title = "5. 再生・録音・音声コマンド",
            Content = """
再生には内蔵 LibVLC オーディオエンジンを採用しており、外部コーデックなしで MP3、AAC、AAC+、OGG、OPUS、FLAC、WAV、M3U、PLS、HLS ストリームを直接再生できます。

再生操作：
• 再生開始：局を選択して Enter、ダブルクリック、または再生ボタンを押します。
• 一時停止／再開：プレーヤーボタンまたは Ctrl+P。
• 停止：停止ボタンまたは Ctrl+S。
• 次／前の局：プレーヤーボタンまたは Ctrl+右矢印 / Ctrl+左矢印。
• ランダム再生：上部バーのボタンまたは Ctrl+L。
• 音量調整：Ctrl+上矢印（+5%）、Ctrl+下矢印（-5%）、Ctrl+M（ミュート）、または音量スライダー。
• ストリーム URL コピー：ツールバー、コンテキストメニュー（Shift+F10）、または Ctrl+Shift+C。

録音機能：
• Ctrl+Shift+R またはプレーヤーのボタンで録音を開始・停止できます。MP3（128 / 192 / 320 kbps）および映像付きストリーム用の AVI 形式に対応し、「録音」タブ（Ctrl+E）で管理できます。

音声コマンド：
• 上部バーまたは Ctrl+Shift+V で音声コマンドパネルを開きます。プライバシー保護のためマイクは既定でオフになっており、明示的に開始した場合のみ聞き取ります。
"""
        },
        new()
        {
            Id = "favorites",
            Title = "6. お気に入り局とマイステーション",
            Content = """
お気に入り局：
• Ctrl+D またはお気に入り追加／削除ボタンで局を登録できます。
• カスタムカテゴリ（新規作成、名前変更、削除、カテゴリ移動）で整理でき、上へ／下へ移動ボタンで順序を変更できます。

マイステーション：
• 公開データベースとは独立して、独自のストリーム URL を手動で追加・編集・削除できます。
• 「ストリームをテスト」（Test Stream）ボタンで接続可否を即座に確認できます。
• データベース更新やアプリ更新を行っても、お気に入りとマイステーションは常に保持されます。
"""
        },
        new()
        {
            Id = "mouse",
            Title = "7. マウスでの操作方法",
            Content = """
Dare World Radio はキーボード操作だけでなく、マウスでも直感的にすべての機能を使えます：

• ナビゲーションタブ：左サイドバーの 18 個のタブをクリックして切り替えます。
• シングルクリック：再生を開始せずに局・国・録音項目を選択します。
• ダブルクリック：局を即座に再生するか、大陸・国・都市を開きます。
• 右クリック（コンテキストメニュー）：再生、お気に入り登録、URL コピー、ストリーム確認などを素早く実行できます。
• ボタンとスライダー：上部バーと下部プレーヤーのボタン操作や、音量スライダーのドラッグ／クリックで調整できます。
• 設定画面：10 個のタブをクリックしてチェックボックスやドロップダウンを変更し、「変更を保存」または「既定に戻す」をクリックします。
"""
        },
        new()
        {
            Id = "settings",
            Title = "8. プログラム設定（全 10 タブ）",
            Content = """
設定画面には固定順で 10 個のタブがあります（クリックまたは左右矢印キーで飛ばさずに移動可能）：
1. 一般：Windows 起動時実行、最小化起動、ウィンドウサイズ、UI 言語。
2. 再生：既定の音量、自動接続、自動再接続、代替ストリーム切替、曲メタデータ、終了時の動作。
3. ラジオデータベース：自動更新間隔、アクティブな局のみ、手動更新、新規局の読み込み、重複削除とキャッシュ。
4. 外観：5 種類のテーマ（ライト、ダーク、ブルー、グリーン、ハイコントラスト）、文字サイズ、ハイコントラスト切替。
5. アクセシビリティ：NVDA/JAWS 向けライブ読み上げ（再生状態、曲名、通知）および音声コマンド言語。
6. プライバシー：再生履歴の有効／無効、履歴削除、ローカルデータ消去。
7. 録音：保存先フォルダー、形式（MP3 / AVI）、MP3 ビットレート。
8. 更新：起動時の更新確認、現在のバージョン、自動アップデータ、手動ダウンロード。
9. ヘルプ：このアクセシブルなガイドおよび TXT / PDF マニュアルのダウンロード。
10. キーボードショートカット：一覧表示、カスタマイズ、競合検出、リセット。

「変更を保存」ボタンを押すと設定が保存され、設定画面が自動的に閉じます。「既定に戻す」ボタンで工場出荷時の設定に復元できます。
"""
        },
        new()
        {
            Id = "languages",
            Title = "9. アプリケーション言語の変更",
            Content = """
Dare World Radio は 17 種類の UI 言語に対応しています：
セルビア語（ラテン文字・キリル文字）、英語、ドイツ語、フランス語、スペイン語、イタリア語、ロシア語、クロアチア語、ボスニア語、スロベニア語、マケドニア語、簡体字中国語、アラビア語（完全な右から左 RTL レイアウト対応）、日本語、ポルトガル語、ポーランド語、トルコ語。

• インストール時に Windows の OS 言語を自動検出し、最適な初期言語を設定します。
• 即時切り替え：設定 → 一般 から言語を選ぶだけで、データや設定を失うことなく UI・アクセシビリティラベル・ヘルプが即座に切り替わります。
"""
        },
        new()
        {
            Id = "shortcuts",
            Title = "10. キーボードショートカット",
            Content = $"""
現在有効なショートカット：

{shortcutBlock}

基本ナビゲーションキー：
• F6：主要パネル間のフォーカス移動（ナビゲーション → 検索 → リスト → プレーヤー）。
• Enter：選択中の局を再生、または項目を開く。
• Backspace / Alt+左矢印：前の画面・階層へ戻る。
• Escape：ダイアログ・メニュー・パネルを閉じる。
• Shift+F10 またはメニューキー：コンテキストメニューを開く。

設定の第 10 タブ（キーボードショートカット）ですべてのショートカットを自由に変更できます。重複は自動検出され、有効な変更は即座に保存され、個別または一括リセットも可能です。
"""
        },
        new()
        {
            Id = "updates",
            Title = "11. 更新の確認と自動アップデート",
            Content = """
設定 → 更新、「このアプリについて」タブ、または Ctrl+U から新しいバージョンを確認できます。

自動アップデートの仕組み：
• 小規模な修正アップデートからメジャーバージョンアップまで完全自動で対応します。
• インストール前にダウンロードパッケージの SHA-256 ハッシュ検証を実施します。
• ウィザード不要の自動インストール：言語選択、ライセンス同意、「次へ」クリックなどの手間はありません。
• 自動終了と自動再起動：アプリが自動で終了して新バージョンをインストールし、自動的に再起動します。
• 更新完了ダイアログ：再起動後にアップデート成功を知らせる確認ダイアログが表示されます。
• 自動クリーンアップ：過去に自動ダウンロードされた古いインストーラーファイルを自動的に削除します。
• 自動ロールバック：万一エラーが発生した場合は安全に旧バージョンへ復旧し、ユーザーデータ（お気に入り、マイステーション、設定、ショートカット、録音、履歴）はすべて保護されます。
"""
        },
        new()
        {
            Id = "accessibility",
            Title = "12. アクセシビリティ（NVDA / JAWS）と連絡先",
            Content = $"""
Dare World Radio は NVDA・JAWS・Windows ナレーターでの快適な利用を前提に設計されています：
• ライブ読み上げ：フォーカスを奪うことなく、再生状態、曲の変更、検索結果件数、通知やエラーを自動で読み上げます。
• TabNavigation="Once"：リストに単一ステップの Tab 移動を採用し、各項目で足止めされずにエリア間を高速移動できます。
• アクセシブルなヘルプとダウンロード可能なマニュアル：ヘルプタブ左側で上下矢印キーによりトピックを選び、Tab を押して行単位または全文読み上げ（NVDA+下矢印 / Insert+下矢印）で確認できます。完全版マニュアルは TXT および PDF 形式でもダウンロード可能です。

作者：Darko Tadić
メール：{LicenseContentProvider.AuthorEmail}
Telegram：{LicenseContentProvider.AuthorTelegramUrl}
GitHub：{UpdateService.OfficialRepoUrl}
"""
        }
    ];
}
