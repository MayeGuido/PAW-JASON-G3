// Voz: Jason lee las fichas en español (SpeechSynthesis) y entiende comandos hablados (SpeechRecognition).
// Los mismos comandos se pueden escribir, por si no hay micrófono o el navegador no reconoce la voz.
(function () {
    var mic = document.getElementById('jx-mic');
    var panel = document.getElementById('jx-voice');
    if (!mic || !panel) {
        return;
    }

    var statusLine = document.getElementById('jx-voice-status');
    var heardLine = document.getElementById('jx-voice-heard');
    var form = document.getElementById('jx-voice-form');
    var input = document.getElementById('jx-voice-text');

    var Recognition = window.SpeechRecognition || window.webkitSpeechRecognition;
    var recognition = null;
    var listening = false;
    var speaking = false;
    var speakingCard = null;
    var utteranceNumber = 0;

    // ---------- Hablar ----------

    function pickVoice(language) {
        var voices = window.speechSynthesis.getVoices();
        var prefix = language.slice(0, 2);
        return voices.filter(function (voice) { return voice.lang.toLowerCase().indexOf(prefix) === 0; })[0] || null;
    }

    function speak(text, language) {
        if (!window.speechSynthesis) {
            return;
        }

        var current = ++utteranceNumber;
        window.speechSynthesis.cancel();

        var utterance = new SpeechSynthesisUtterance(text);
        utterance.lang = language || 'es-ES';
        var voice = pickVoice(utterance.lang);
        if (voice) {
            utterance.voice = voice;
        }

        // Mientras habla no escucha, para no oírse a sí mismo
        speaking = true;
        stopRecognition();

        utterance.onend = utterance.onerror = function () {
            if (current !== utteranceNumber) {
                return;
            }
            speaking = false;
            markSpeaking(null);
            startRecognition();
        };

        window.speechSynthesis.speak(utterance);
    }

    function silence() {
        utteranceNumber++;
        speaking = false;
        if (window.speechSynthesis) {
            window.speechSynthesis.cancel();
        }
        markSpeaking(null);
        startRecognition();
    }

    function say(message) {
        statusLine.textContent = message;
        speak(message);
    }

    // ---------- Fichas ----------

    function visibleCards() {
        return Array.prototype.slice.call(document.querySelectorAll('.jx-item-grid .jx-item'))
            .filter(function (card) { return !card.hidden; });
    }

    function currentCard() {
        var cards = visibleCards();
        var marked = cards.filter(function (card) { return card.classList.contains('jx-current'); })[0];
        if (marked) {
            return marked;
        }
        return cards.filter(function (card) { return card.getBoundingClientRect().bottom > 160; })[0] || cards[0] || null;
    }

    function mark(card) {
        document.querySelectorAll('.jx-current').forEach(function (other) { other.classList.remove('jx-current'); });
        if (card) {
            card.classList.add('jx-current');
            card.scrollIntoView({ behavior: 'smooth', block: 'center' });
        }
    }

    function markSpeaking(card) {
        if (speakingCard) {
            var previous = speakingCard.querySelector('[data-listen]');
            if (previous) {
                previous.textContent = 'Escuchar';
            }
        }
        speakingCard = card;
        if (card) {
            var button = card.querySelector('[data-listen]');
            if (button) {
                button.textContent = 'Detener';
            }
        }
    }

    function read(card) {
        if (!card) {
            say('No hay fichas en esta pantalla.');
            return;
        }

        mark(card);
        statusLine.textContent = 'Preparando la lectura...';

        window.JasonTranslate.textOf(card).then(function (result) {
            var source = card.querySelector('.jx-item-top span');
            var text = (source ? source.textContent + '. ' : '') + result.texts.join('. ');
            statusLine.textContent = 'Leyendo: ' + result.texts[0];
            speak(text, result.language);
            markSpeaking(card);
        });
    }

    function move(step) {
        var cards = visibleCards();
        if (cards.length === 0) {
            say('No hay fichas en esta pantalla.');
            return;
        }
        var marked = cards.indexOf(document.querySelector('.jx-current'));
        var next = marked === -1 ? 0 : (marked + step + cards.length) % cards.length;
        read(cards[next]);
    }

    function save() {
        var card = currentCard();
        if (!card) {
            say('No hay fichas en esta pantalla.');
            return;
        }

        mark(card);
        var submit = card.querySelector('form button[type="submit"]');
        if (submit) {
            submit.click();
        } else if (card.querySelector('.jx-btn-saved')) {
            say('Esa ficha ya está guardada.');
        } else {
            say('Para guardar necesitas iniciar sesión.');
        }
    }

    // ---------- Filtros y navegación ----------

    function go(url) {
        window.location.href = url;
    }

    function contentUrl(changes) {
        var params = new URLSearchParams(window.location.pathname.toLowerCase().indexOf('/content') === 0 ? window.location.search : '');
        Object.keys(changes).forEach(function (key) {
            if (changes[key]) {
                params.set(key, changes[key]);
            } else {
                params.delete(key);
            }
        });
        var query = params.toString();
        return '/Content' + (query ? '?' + query : '');
    }

    // Filtra las fichas de la pantalla sin recargar. Devuelve cuántas quedaron a la vista.
    function filterCards(attribute, value) {
        var count = 0;
        document.querySelectorAll('.jx-item-grid .jx-item').forEach(function (card) {
            card.hidden = value !== null && card.getAttribute(attribute) !== value;
            card.classList.remove('jx-current');
            if (!card.hidden) {
                count++;
            }
        });
        return count;
    }

    function filterByType(type, name) {
        var count = type === null ? filterCards('data-type', null) : filterCards('data-type', type);
        var urlType = new URLSearchParams(window.location.search).get('type');

        // Si en pantalla no hay (o ya venía filtrada por otro tipo), se le pide a la Web
        if (!document.querySelector('.jx-item-grid') || count === 0 || urlType) {
            go(contentUrl({ type: type, cat: null }));
            return;
        }
        say('Mostrando ' + name + ': ' + count + (count === 1 ? ' ficha.' : ' fichas.'));
    }

    function filterByCategory(category, name) {
        if (!document.querySelector('.jx-item-grid')) {
            go(contentUrl({ cat: category, type: null }));
            return;
        }

        var count = filterCards('data-category', category);
        if (count === 0) {
            filterCards('data-category', null);
            say('En esta pantalla no hay fichas de ' + name + '.');
            return;
        }
        say('Mostrando ' + name + ': ' + count + (count === 1 ? ' ficha.' : ' fichas.'));
    }

    function openPage(url, name, onlyIfLinked) {
        if (onlyIfLinked && !document.querySelector('.jx-nav a[href^="' + url + '"]')) {
            say('Para abrir ' + name + ' necesitas una cuenta con permiso.');
            return;
        }
        go(url);
    }

    // ---------- Globo 3D (pantalla Mapa, js/globe.js) ----------

    function flyTo(name) {
        if (!window.JasonGlobe) {
            go('/Map');
            return;
        }
        var found = window.JasonGlobe.focus(name);
        say(found ? 'Volando a ' + found + '.' : 'No encontré ' + name + ' en el mapa.');
    }

    function globeTour() {
        if (!window.JasonGlobe) {
            sessionStorage.setItem('jx-tour', '1');
            go('/Map');
            return;
        }
        window.JasonGlobe.tour();
    }

    // El recorrido habla solo: mientras dura se deja de escuchar para que Jason no se oiga a sí mismo
    document.addEventListener('jx-globe-tour', function () {
        if (panel.hidden) {
            return;
        }
        listening = false;
        stopRecognition();
        statusLine.textContent = 'Recorrido guiado. Toca Detener recorrido o escribe silencio para parar.';
    });

    // ---------- Comandos ----------

    function normalize(text) {
        return text.toLowerCase()
            .normalize('NFD').replace(/[̀-ͯ]/g, '')
            .replace(/[^a-z0-9 ]/g, ' ')
            .replace(/\s+/g, ' ')
            .trim();
    }

    var commands = [
        [/^(para|para ya|alto|detente|detener|silencio|callate|basta|stop)$/, function () {
            if (window.JasonGlobe) {
                window.JasonGlobe.stop();
            }
            silence();
            statusLine.textContent = 'En silencio.';
        }],
        [/\b(ayuda|comandos|que puedo decir)\b/, function () { say('Puedes decir: traduce, léeme, siguiente, guarda esta, muestra audio, o ve a configuración.'); }],
        [/(original|en ingles|quita.* traduccion)/, function () { window.JasonTranslate.setActive(false); say('Mostrando el idioma original.'); }],
        [/\btradu/, function () {
            if (!document.getElementById('jx-translate')) {
                sessionStorage.setItem('jx-es', '1');
                go('/Content');
                return;
            }
            window.JasonTranslate.setActive(true);
            say('Traduciendo al español.');
        }],
        [/\bsiguiente\b/, function () { move(1); }],
        [/\banterior\b/, function () { move(-1); }],
        [/\b(lee|leeme|leer|lees|escuchar|dime)\b/, function () { read(currentCard()); }],
        [/^(guarda|guardar|guardala|guardame)\b/, save],
        [/\bguardad/, function () { go(contentUrl({ tab: 'saved', type: null, cat: null })); }],
        [/(desde las fuentes|en vivo|contenido nuevo)/, function () { go(contentUrl({ tab: 'feed', type: null, cat: null })); }],
        // Globo 3D: van antes de "ve a configuración" para que "gira a nasa" no se confunda
        [/\b(gira|girar|viaja|vuela|llevame|lleva el globo) (a|hacia|al|por) (.+)$/, function (command) { flyTo(command.replace(/^.*?\b(gira|girar|viaja|vuela|llevame|lleva el globo) (a|hacia|al|por) /, '')); }],
        [/\b(recorrido|tour|paseo)\b/, function () { globeTour(); }],
        [/\b(mapa|globo)\b/, function () { go('/Map'); }],
        [/\b(configuracion|ajustes)\b/, function () { openPage('/Settings', 'configuración', true); }],
        [/\bimportar\b/, function () { openPage('/Exchange/Import', 'importar', true); }],
        [/\b(inicio|pagina principal)\b/, function () { go('/'); }],
        [/\bfuentes\b/, function () { go('/Sources'); }],
        [/\b(audio|audios|musica|canciones|cancion)\b/, function () { filterByType('audio', 'audio'); }],
        [/\bvideos?\b/, function () { filterByType('video', 'videos'); }],
        [/\bgifs?\b/, function () { filterByType('gif', 'gifs'); }],
        [/\b(imagen|imagenes|fotos?)\b/, function () { filterByType('image', 'imágenes'); }],
        [/\btextos?\b/, function () { filterByType('text', 'texto'); }],
        [/\b(todo|todos|todas)\b/, function () { filterByType(null, 'todo'); }],
        [/\bciencia\b/, function () { filterByCategory('ciencia', 'ciencia'); }],
        [/\btecnologia\b/, function () { filterByCategory('tecnologia', 'tecnología'); }],
        [/\blibros?\b/, function () { filterByCategory('libros', 'libros'); }],
        [/\bmemes?\b/, function () { filterByCategory('memes', 'memes'); }],
        [/\b(entretenimiento|series)\b/, function () { filterByCategory('entretenimiento', 'entretenimiento'); }],
        // Va después de los temas: "noticias de ciencia" debe mostrar ciencia
        [/\bnoticias?\b/, function () { filterByCategory('noticias', 'noticias'); }],
        [/\b(contenido|fichas)\b/, function () { go('/Content'); }]
    ];

    function run(text) {
        var command = normalize(text);
        if (!command) {
            return;
        }

        heardLine.hidden = false;
        heardLine.textContent = '“' + text.trim() + '”';

        var match = commands.filter(function (entry) { return entry[0].test(command); })[0];
        if (match) {
            match[1](command);
        } else {
            say('No entendí. Di ayuda para ver los comandos.');
        }
    }

    // ---------- Escuchar ----------

    function startRecognition() {
        if (!recognition || !listening || speaking) {
            return;
        }
        try {
            recognition.start();
        } catch (error) {
            // Ya estaba escuchando
        }
    }

    function stopRecognition() {
        if (recognition) {
            recognition.abort();
        }
    }

    function setupRecognition() {
        if (!Recognition) {
            return;
        }

        recognition = new Recognition();
        recognition.lang = 'es-CR';
        recognition.continuous = false;
        recognition.interimResults = false;

        recognition.onresult = function (event) {
            run(event.results[event.results.length - 1][0].transcript);
        };

        recognition.onerror = function (event) {
            if (event.error === 'not-allowed' || event.error === 'service-not-allowed') {
                listening = false;
                statusLine.textContent = 'El navegador no dio permiso para el micrófono. Puedes escribir el comando.';
            } else if (event.error === 'network' || event.error === 'audio-capture') {
                listening = false;
                statusLine.textContent = 'No se pudo usar el micrófono (revisa internet o usa Chrome). Puedes escribir el comando.';
            }
        };

        // El navegador deja de escuchar después de cada frase: se vuelve a empezar
        recognition.onend = function () {
            window.setTimeout(startRecognition, 250);
        };
    }

    function open() {
        panel.hidden = false;
        mic.classList.add('on');
        mic.setAttribute('aria-pressed', 'true');
        sessionStorage.setItem('jx-voice', '1');

        listening = !!recognition;
        statusLine.textContent = listening
            ? 'Te escucho. Di un comando.'
            : 'Este navegador no reconoce la voz. Escribe el comando.';
        startRecognition();
    }

    function close() {
        listening = false;
        stopRecognition();
        silence();
        panel.hidden = true;
        mic.classList.remove('on');
        mic.setAttribute('aria-pressed', 'false');
        sessionStorage.setItem('jx-voice', '0');
    }

    mic.addEventListener('click', function () {
        if (panel.hidden) {
            open();
        } else {
            close();
        }
    });

    document.getElementById('jx-voice-close').addEventListener('click', close);

    form.addEventListener('submit', function (event) {
        event.preventDefault();
        run(input.value);
        input.value = '';
    });

    document.addEventListener('click', function (event) {
        var button = event.target.closest('[data-listen]');
        if (!button) {
            return;
        }

        var card = button.closest('.jx-item');
        if (speaking && speakingCard === card) {
            silence();
        } else {
            read(card);
        }
    });

    window.addEventListener('beforeunload', function () {
        if (window.speechSynthesis) {
            window.speechSynthesis.cancel();
        }
    });

    setupRecognition();

    // Un filtro por categoría pedido desde otra pantalla
    var category = new URLSearchParams(window.location.search).get('cat');
    if (category) {
        filterCards('data-category', category);
    }

    // Si la voz estaba encendida, sigue encendida al cambiar de pantalla
    if (sessionStorage.getItem('jx-voice') === '1') {
        open();
    }

    // "Recorrido" dicho desde otra pantalla: empieza cuando el globo ya cargó
    window.addEventListener('load', function () {
        if (sessionStorage.getItem('jx-tour') === '1' && window.JasonGlobe) {
            sessionStorage.removeItem('jx-tour');
            window.setTimeout(globeTour, 1200);
        }
    });
})();
