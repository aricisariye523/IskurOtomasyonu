// Selçuk Üniversitesi İŞKUR Otomasyonu — ortak arayüz davranışları
(function () {
    'use strict';
    var body = document.body;
    var MASAUSTU = window.matchMedia('(min-width: 992px)');
    var DAR_ANAHTAR = 'su-menu-dar';

    function depolaOku(k) { try { return localStorage.getItem(k); } catch (e) { return null; } }
    function depolaYaz(k, v) { try { localStorage.setItem(k, v); } catch (e) { /* gizli mod */ } }

    // Masaüstünde daraltılmış menü tercihini hatırla
    if (depolaOku(DAR_ANAHTAR) === '1') body.classList.add('menu-dar');

    function menuAcKapat() {
        if (MASAUSTU.matches) {
            body.classList.toggle('menu-dar');
            depolaYaz(DAR_ANAHTAR, body.classList.contains('menu-dar') ? '1' : '0');
        } else {
            body.classList.toggle('menu-acik');
            var acik = body.classList.contains('menu-acik');
            document.querySelectorAll('[data-menu-ac]').forEach(function (b) { b.setAttribute('aria-expanded', acik ? 'true' : 'false'); });
            if (acik) { var ilk = document.querySelector('.su-menu .su-link'); if (ilk) ilk.focus(); }
        }
    }
    function menuKapat() { body.classList.remove('menu-acik'); }

    document.querySelectorAll('[data-menu-ac]').forEach(function (b) { b.addEventListener('click', menuAcKapat); });
    document.querySelectorAll('[data-menu-kapat]').forEach(function (b) { b.addEventListener('click', menuKapat); });
    document.addEventListener('keydown', function (e) { if (e.key === 'Escape') menuKapat(); });
    MASAUSTU.addEventListener ? MASAUSTU.addEventListener('change', menuKapat) : null;

    // Menü grupları açılır / kapanır, durum hatırlanır
    document.querySelectorAll('.su-grup').forEach(function (g) {
        var anahtar = 'su-grup-' + g.getAttribute('data-grup');
        var btn = g.querySelector('.su-grup-baslik');
        var aktifVar = g.querySelector('.su-link.aktif');
        var kayit = depolaOku(anahtar);
        if (kayit === 'kapali' && !aktifVar) g.classList.add('kapali');
        if (kayit === 'acik') g.classList.remove('kapali');
        if (btn) {
            btn.setAttribute('aria-expanded', g.classList.contains('kapali') ? 'false' : 'true');
            btn.addEventListener('click', function () {
                g.classList.toggle('kapali');
                var kapali = g.classList.contains('kapali');
                btn.setAttribute('aria-expanded', kapali ? 'false' : 'true');
                depolaYaz(anahtar, kapali ? 'kapali' : 'acik');
            });
        }
    });

    // Onay isteyen formlar: <form data-onay="Emin misiniz?">
    document.addEventListener('submit', function (e) {
        var f = e.target;
        var mesaj = f.getAttribute && f.getAttribute('data-onay');
        var gonderen = e.submitter;
        if (gonderen && gonderen.getAttribute('data-onay')) mesaj = gonderen.getAttribute('data-onay');
        if (mesaj && !window.confirm(mesaj)) { e.preventDefault(); return; }
        if (gonderen && !gonderen.hasAttribute('data-coklu')) {
            setTimeout(function () { gonderen.disabled = true; }, 0);
            setTimeout(function () { gonderen.disabled = false; }, 6000);
        }
    }, true);

    // Tümünü seç kutuları: <input type="checkbox" data-tumunu-sec="secilenler">
    document.querySelectorAll('[data-tumunu-sec]').forEach(function (k) {
        k.addEventListener('change', function () {
            var ad = k.getAttribute('data-tumunu-sec');
            document.querySelectorAll('input[type=checkbox][name="' + ad + '"]').forEach(function (c) { c.checked = k.checked; });
        });
    });

    // Otomatik gönderilen filtreler: <select data-otomatik-gonder>
    document.querySelectorAll('[data-otomatik-gonder]').forEach(function (s) {
        s.addEventListener('change', function () { if (s.form) s.form.submit(); });
    });

    // Başarı mesajları birkaç saniye sonra kaybolur
    document.querySelectorAll('.alert[data-kendiliginden-kapan]').forEach(function (a) {
        setTimeout(function () { a.style.transition = 'opacity .4s'; a.style.opacity = '0'; setTimeout(function () { a.remove(); }, 450); }, 6000);
    });
})();
