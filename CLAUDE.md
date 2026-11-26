# Cum scriem cod în acest proiect

Aplicația rulează în producție, la o firmă: codul trebuie să fie corect, curat și ușor de urmărit, fără
peticeli și fără supra-inginerie. Ce face aplicația și cum e organizată sunt în `README.md`. Comentariile,
mesajele din interfață și mesajele de commit sunt în română.

## Reguli

1. **Cauza, nu simptomul.** Întâi reproduci problema cu un test care pică, scrii cauza într-o frază și
   repari în stratul care o deține. Dacă reparația are nevoie de un comentariu despre interiorul unei
   biblioteci, designul e greșit.
2. **Determinist.** Timpul vine doar din `TimeProvider`. Orice lucru în fundal are pornire și oprire
   explicite, pe care se poate conta. Testele nu depind de ceasul real sau de ordinea firelor.
3. **Fără constante care compensează alt pas.** O valoare calculată ca să anuleze efectul altui pas arată
   că pasul acela e în locul greșit.
4. **O bibliotecă externă stă într-un singur modul.** Ce e specific ei nu apare în alte fișiere sub forma
   „dacă e de la X, fă altfel”.
5. **Cel mai simplu design corect.** Fără abstracții fără un al doilea utilizator, dar nici scurtături care
   țin doar până la următoarea versiune a unei biblioteci.
6. **Fiecare resursă are un proprietar**, care o creează și o eliberează (cronometre, conexiuni, texturi).
7. **Măsori, nu presupui:** performanța, dimensiunile, duratele.

## Pașii unei schimbări

1. Clarifici ce se cere și ce nu are voie să se schimbe.
2. Testul întâi: reproduce bugul sau descrie funcționalitatea.
3. Cauza sau designul, în 2–3 rânduri, înainte de cod; pentru ce nu e banal, le arăți înainte.
4. Implementezi minimul corect, în stratul potrivit.
5. Verifici: toate testele (.NET și `npm test`), build fără avertismente, iar pentru interfață, capturi.
6. Recitești diff-ul ca un reviewer: responsabilități, nume, cod mort, comentarii care spun „de ce”.
7. Commit mic, pe o ramură, cu „de ce” în mesaj; în `main` numai la cerere, iar acolo CI verde (CI
   rulează doar pe `main`, ca să nu consume minute: pe ramură verificarea e cea locală, de la pasul 5).

## Gata înseamnă

- Testul nou trece, iar fără schimbare ar pica.
- Niciun test nu depinde de ceasul real sau de noroc.
- Fără constante magice și fără cazuri speciale pentru o bibliotecă în afara modulului ei.
- Comentariile și `README.md` spun ce face codul, nu cum a fost ocolită o problemă.
