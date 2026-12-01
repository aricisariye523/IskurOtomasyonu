// Aylık çalışma planı takvimi: renk, açıklama alanı ve haftalık gün sayacı
(function () {
    'use strict';
    var kok = document.querySelector('[data-takvim]');
    if (!kok) return;
    var enAz = parseInt(kok.getAttribute('data-en-az') || '1', 10);
    var enFazla = parseInt(kok.getAttribute('data-en-fazla') || '3', 10);
    var DILIM_AD = { TamGun: 'Tam gün', Sabah: 'Öğleden önce', OgledenSonra: 'Öğleden sonra' };

    function gunGuncelle(gun) {
        var secim = gun.querySelector('select.tk-secim');
        if (!secim) return;
        var deger = secim.value;
        var uyarilar = (gun.getAttribute('data-aciklama-gerekir') || '').split(',').filter(Boolean);
        var notAlani = gun.querySelector('.tk-not');
        var durum = gun.querySelector('.tk-durum');
        var isaret = gun.querySelector('.tk-isaret');
        var gerekli = deger && uyarilar.indexOf(deger) >= 0;

        gun.classList.remove('r-yesil', 'r-sari', 'r-gri', 'r-kirmizi');
        if (!deger) {
            gun.classList.add(gun.getAttribute('data-varsayilan-renk') || 'r-gri');
            durum.textContent = gun.getAttribute('data-varsayilan-durum') || 'Belirlenmedi';
            isaret.textContent = gun.getAttribute('data-varsayilan-ikon') || '○';
        } else if (gerekli) {
            gun.classList.add('r-sari');
            durum.textContent = 'Seçildi • ' + DILIM_AD[deger] + ' (ders çakışması — açıklama yazın)';
            isaret.textContent = '!';
        } else {
            gun.classList.add('r-yesil');
            durum.textContent = 'Seçildi • ' + DILIM_AD[deger];
            isaret.textContent = '✓';
        }
        if (notAlani) {
            notAlani.hidden = !gerekli && !notAlani.value;
            notAlani.required = !!gerekli;
        }
    }

    function haftalariGuncelle() {
        var toplam = 0;
        kok.querySelectorAll('.tk-hafta').forEach(function (h) {
            var sayi = 0;
            h.querySelectorAll('.tk-gun[data-tarih]').forEach(function (g) {
                var s = g.querySelector('select.tk-secim');
                if (s ? s.value : g.getAttribute('data-secili') === '1') sayi++;
            });
            sayi += parseInt(h.getAttribute('data-komsu') || '0', 10);
            toplam += sayi;
            var ozet = h.querySelector('.tk-hafta-ozet');
            if (!ozet) return;
            ozet.querySelector('b').textContent = sayi;
            var muaf = h.getAttribute('data-muaf') === '1';
            var hata = sayi > enFazla || (!muaf && sayi < enAz);
            ozet.classList.toggle('hata', hata);
            ozet.classList.toggle('tamam', !hata && sayi > 0);
            var ipucu = ozet.querySelector('small');
            if (ipucu) ipucu.textContent = sayi > enFazla ? 'en fazla ' + enFazla + '!' : (!muaf && sayi < enAz ? 'en az ' + enAz + ' gün' : (muaf ? 'sınav/kısmi hafta' : 'uygun'));
        });
        var t = document.querySelector('[data-toplam-gun]');
        if (t) t.textContent = toplam;
    }

    kok.querySelectorAll('.tk-gun[data-tarih]').forEach(function (g) {
        var s = g.querySelector('select.tk-secim');
        if (s) {
            s.addEventListener('change', function () { gunGuncelle(g); haftalariGuncelle(); });
            gunGuncelle(g);
        }
    });
    haftalariGuncelle();

    // Kaydetmeden çıkma uyarısı
    var form = kok.closest('form');
    if (form) {
        var degisti = false;
        form.addEventListener('change', function () { degisti = true; });
        form.addEventListener('submit', function () { degisti = false; });
        window.addEventListener('beforeunload', function (e) { if (degisti) { e.preventDefault(); e.returnValue = ''; } });
    }
})();
