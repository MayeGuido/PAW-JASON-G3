// Traduce al español los títulos y las descripciones de las fichas.
// Solo se traducen las fichas que se van viendo, para no gastar el límite del traductor gratuito.
(function () {
    var CACHE_KEY = 'jx-es-cache';
    var button = document.getElementById('jx-translate');
    var active = false;
    var pending = [];
    var timer = null;
    var cache = readCache();

    function readCache() {
        try {
            return JSON.parse(localStorage.getItem(CACHE_KEY)) || {};
        } catch (error) {
            return {};
        }
    }

    function saveCache() {
        try {
            var keys = Object.keys(cache);
            // No dejar crecer el cache sin límite
            keys.slice(0, Math.max(0, keys.length - 600)).forEach(function (key) { delete cache[key]; });
            localStorage.setItem(CACHE_KEY, JSON.stringify(cache));
        } catch (error) {
            // Sin espacio o sin permiso: solo se pierde el cache
        }
    }

    function textElements(card) {
        return Array.prototype.slice.call(card.querySelectorAll('[data-translate]'));
    }

    function originalOf(element) {
        if (element.dataset.original === undefined) {
            element.dataset.original = element.textContent.trim();
        }
        return element.dataset.original;
    }

    // Pide a la Web las traducciones que todavía no están guardadas
    function fetchTranslations(texts) {
        var missing = texts.filter(function (text, index) {
            return text && cache[text] === undefined && texts.indexOf(text) === index;
        });

        if (missing.length === 0) {
            return Promise.resolve();
        }

        var token = document.querySelector('meta[name="jx-token"]');

        return fetch('/Translate', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': token ? token.content : ''
            },
            body: JSON.stringify({ texts: missing })
        }).then(function (response) {
            return response.json().catch(function () { return {}; }).then(function (data) {
                if (!response.ok || !data.texts) {
                    throw new Error(data.message || 'No se pudo traducir.');
                }
                missing.forEach(function (text, index) { cache[text] = data.texts[index]; });
                saveCache();
            });
        });
    }

    function paint(card) {
        textElements(card).forEach(function (element) {
            var original = originalOf(element);
            element.textContent = active && cache[original] !== undefined ? cache[original] : original;
        });
    }

    function translateCards(cards) {
        var texts = [];
        cards.forEach(function (card) {
            textElements(card).forEach(function (element) { texts.push(originalOf(element)); });
        });

        return fetchTranslations(texts).then(function () {
            cards.forEach(paint);
        });
    }

    // Junta las fichas que aparecen en pantalla y las pide de a pocas
    function queue(card) {
        if (pending.indexOf(card) === -1) {
            pending.push(card);
        }
        clearTimeout(timer);
        timer = setTimeout(flush, 150);
    }

    function flush() {
        var batch = pending.splice(0, 6);
        if (!active || batch.length === 0) {
            return;
        }

        translateCards(batch).then(flush).catch(function (error) {
            pending = [];
            setActive(false);
            showError(error.message);
        });
    }

    function showError(message) {
        if (window.Swal) {
            window.Swal.fire({ toast: true, position: 'top-end', icon: 'error', title: message, showConfirmButton: false, timer: 6000 });
        } else {
            window.alert(message);
        }
    }

    var observer = 'IntersectionObserver' in window
        ? new IntersectionObserver(function (entries) {
            entries.forEach(function (entry) {
                if (entry.isIntersecting && active) {
                    queue(entry.target);
                }
            });
        }, { rootMargin: '200px' })
        : null;

    function setActive(value) {
        active = value;
        sessionStorage.setItem('jx-es', value ? '1' : '0');

        if (button) {
            button.textContent = value ? 'Ver en idioma original' : 'Traducir al español';
            button.setAttribute('aria-pressed', value ? 'true' : 'false');
        }

        var cards = document.querySelectorAll('.jx-item-grid .jx-item');
        if (observer) {
            observer.disconnect();
        }

        cards.forEach(function (card) {
            if (!value) {
                paint(card);
            } else if (observer) {
                observer.observe(card);
            } else {
                queue(card);
            }
        });
    }

    if (button) {
        button.addEventListener('click', function () { setActive(!active); });

        if (sessionStorage.getItem('jx-es') === '1') {
            setActive(true);
        }
    }

    // Lo usa la voz: devuelve el título y la descripción de una ficha en español
    window.JasonTranslate = {
        setActive: setActive,
        textOf: function (card) {
            var originals = textElements(card).map(originalOf);

            return fetchTranslations(originals)
                .then(function () {
                    return { language: 'es-ES', texts: originals.map(function (text) { return cache[text] || text; }) };
                })
                .catch(function () {
                    // Si no se puede traducir, se lee en el idioma original
                    return { language: 'en-US', texts: originals };
                });
        }
    };
})();
