# Sve fizičke stezaljke CPU 1214C AC/DC/RLY

Izvor rasporeda: Siemens, S7-1200 Programmable controller, CPU 1214C wiring diagrams, tablica 2 (6ES7214-1BG40-0XB0): https://docs.tia.siemens.cloud/r/simatic_s7_1200_manual_collection_eses_20/technical-specifications/cpu-1214c/cpu-1214c-wiring-diagrams?contentId=p3odk09gwpNfer9jMauCJg

Ukupno 35: X10 (20), X11 (3), X12 (12). Puni pregled obuhvaća sve fizičke DI, AI, DO, napajanje i zajedničke stezaljke; ne uključuje Ethernet kao stezaljku. Adrese vrijede za početne adrese 0 i 64 u nastavnom projektu. Dodatni fizički priključci CPU-a ne stvaraju nove prednje priključnice R5. Prednji R5 zadržava 76 priključnica, osam DI, četiri suha međurelejna kontakta i dva ugrađena potenciometra. P1/P2 su interno povezani s AI0/AI1 neovisno o odabranom pokusu; to ne znači da ih program koristi. 230 V AC je simbolički; poljski model radi na 24 V DC. X10:4/5 je izlaz za napajanje senzora, a ne ulaz napajanja CPU-a. Ne koristiti nastavne crteže za stvarno mrežno ožičenje.

Oznake: SPOJENO = vodič je prisutan, ne nužno napon ili zatvoren krug; SLOBODNO = raspoloživa prednja ili očekivana priključnica bez voda; 1/2 VODA = samo jedan kraj prednjeg suhog kontakta ima vodič; REZERVA = izvan trenutačnog pokusa ili bez prednje priključnice; UGRAĐENO = interno/zajedničko; SIMBOLIČKI = prikaz napajanja; VIRTUALNO = komunikacijski bit, nije poljski vodič. Kod radova na cesti svaka CPU dobiva vlastitu kartu svih 35 stezaljki.

%I1.0–%I1.3 u lokalnim analognim programima su pomoćne usporedbe, ne stvarna ožičenja fizičkih DI. %I1.4 u SIM tablici V14 jest ručno zadana dozvola, ne dodatna prednja priključnica. 
