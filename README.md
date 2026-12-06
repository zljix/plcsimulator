# PLC simulator 0.55 · nastavni panel

[Oba Windows izdanja za preuzimanje](https://zljix.github.io/plcsimulator/windows-izdanja/)

**Windows v2.1** otvara samo prednju ploču PLC-700 R5 u samostalnom prozoru. Program izrađuješ u TIA Portalu V14 i učitavaš u virtualnu CPU. Digitalne i analogne ulaze prepisuješ iz panela u SIM tablicu standardnog S7-PLCSIM V14; očitane Q izlaze unosiš u panel. Nema automatskog API mosta. Puni nastavni simulator dostupan je kao izdanje 0.55. [Windows v2.1 x64](downloads/PLC700_R5_TIA_V14_v2.1_Windows_x64.zip) · [Upute za R5 i TIA](WindowsV2/Upute.txt)

[Otvori simulator](https://zljix.github.io/plcsimulator/) · [Pokreni E-01 u LAD-u](https://zljix.github.io/plcsimulator/?pokus=e01&uredi=lad) · [Otvori brojilo u FBD-u](https://zljix.github.io/plcsimulator/?pokus=e07&uredi=fbd) · [Windows x64](downloads/PLC_panel_S7-1200_1214C_v0.55_Windows_x64.zip)

Početna postaja je PLC-700 R5 s CPU-om S7-1200 CPU 1214C AC/DC/RLY, zaslonom KTP700 Basic PN i 76 priključnica. Postavi S0 na 0 za izbor pokusa i prespajanje vodiča. Otvori **Programiraj · LAD / FBD** za izradu ili uređivanje mreža. Klikom na **Prenesi u lokalni PLC** program se izvršava u lokalnom simulatoru. Uključi napajanje i S0. Pod **Prati sve mreže** možeš pratiti istu logiku u oba jezika.

Na postaji R5 odaberi **Cijeli zaslon** za rad izravno na prednjoj ploči. Tipkala, sklopke, priključnice i KTP700 Basic PN ostaju aktivni. **Vrati radni prikaz** ili **Esc** vraća izbornike uz očuvanje pokusa, napajanja i ožičenja. Pri sljedećem uobičajenom otvaranju vraća se raspored panela. Za skrivanje alatnih traka preglednika nakon ponovnog pokretanja dostupan je gumb **Proširi na cijeli zaslon uređaja**.

Web izvodi sve pokuse lokalno. Windows izdanja sadrže upute za ručnu razmjenu sa SIM tablicom V14.

R5 otvara E-01 s isključenim napajanjem. Učenik predviđa rezultat, uključuje panel i S0, mijenja jedan signal i uspoređuje naredbu PLC-a sa stanjem stvarno spojenog trošila. Prvi dvosat povezuje E-01 i E-06. E-01–E-09 obuhvaćaju tipkala, sklopke, vremenske funkcije, samodržanje, brojilo i alarm. **E-10 · Senzori i signalizacija** zadržava stari identifikator `sensors` i prihvaća poveznicu `?pokus=e10`. E-11–E-13 uvode analogne ulaze. Na manjem zaslonu odabir postaje, pokus i očitanja dolaze prije crteža. P1 i P2 mogu se ugađati za 0,1 V.

**Prati sve mreže** prikazuje LAD ili FBD. Odabirom naslova povećava se pojedinačna mreža uz pregled cijelog programa. U radovima na cesti odabir PLC-a A ili PLC-a B mijenja i pregled i povećanu mrežu.

Uređivač sprema lokalni `.plcprog.json` s logikom, jezikom, vodičima i polaznim pokusom. U Windows izdanju analogni projekti uključuju tablicu adresa i naziv izvornog TIA primjera. Windows gumb za SCL preuzima polazni blok. Za ispitivanje izmijenjene učeničke logike u TIA Portalu izmjenu treba provesti i u TIA bloku. U punom Windows izdanju oba mjesta za preuzimanje TIA paketa rade i bez interneta u datoteci Panel.html.

U pokusu **Radovi na cesti** svaki kraj suženja ima svoj PLC i semafor. PLC A preko simulirane Wi-Fi veze predaje dozvolu PLC-u B. PLC B potvrđuje kraj svojeg prolaza. Svaki PLC uključuje zeleno 285 s, žuto 3 s pa crveno 12 s radi pražnjenja suženja. Početak pokusa i povratak veze uključuju 12 s zajedničkog crvenog. U **Poruke između PLC-ova** možeš očitati predajni bit i vrijeme posljednje dozvole ili potvrde. Shema prikazuje lokalne izlaze obiju CPU. U LAD prikazu biraš program PLC-a A ili PLC-a B. [Otvori radove na cesti](https://zljix.github.io/plcsimulator/?pokus=radovi)

Dva PLC-a i njihov bežični most izvršavaju se u lokalnom simulatoru. U standardnom PLCSIM V14 program svakog PLC-a provjerava se zasebno, uz ručno zadavanje komunikacijskih signala.

U izborniku su dostupni i ručni panel, transportna traka, razvrstavanje, prometni pokusi i pametna kuća. U punom Windows izdanju za R5 je dostupna ručna razmjena I/Q sa SIM tablicom V14. [LAD programi i upute za TIA Portal i PLCSIM](downloads/PLC_TIA_PLCSIM_0.55.zip)

U polju **Analogni ulazi** potenciometar P1 podešava AI0, a P2 podešava AI1. Svaka skala ide od 0 do 10 V. Sklopka S0 nalazi se u sredini polja **Radna grana**, iznad potenciometara. Na KTP700 Basic PN u prikazu Ulazi i izlazi očitava se 0–27648. S0 uključuje napajanje potenciometara.

Pri povlačenju preko neoznačenog donjeg dijela potenciometar ostaje na istom kraju skale. Za precizno ugađanje koriste se strelice (0,1 V) ili Page Up / Page Down (1 V).

P1 i P2 imaju tri lokalna pokusa u izborniku **Pokus i program**. E-11 ispituje prag od 5 V, E-12 uspoređuje mjerenje i zadanu vrijednost, a E-13 ispituje naponski prozor. Kontakti %I1.0–%I1.3 predstavljaju rezultate usporedbi u simulatoru. Ti kontakti nisu fizički analogni ulazi CPU-a. U TIA V14 analogne usporedbe implementiraju se izravno nad IW64 i IW66.

## Školska provjera E-06 i E-11

Na [stranici Windows izdanja](https://zljix.github.io/plcsimulator/windows-izdanja/#provjera-v14) preuzmi paket za samostalni R5 v2.1 ili puni simulator 0.55. Raspakiraj ga i otvori `Provjera_V14.html`. U istom su direktoriju izvorni `FB_E06.scl` i `FB_E11.scl`. Zapisnik povezuje njihove parametre s adresama u OB1 i vodi kroz devet digitalnih i sedam analognih mjerenja. Unosi se stvarno stanje iz SIM tablice i s panela. Djelomičan ili dovršen zapisnik može se spremiti u JSON, ponovno otvoriti ili ispisati.

U izdanju 0.55 otpuštanje tipke START ili STOP ažurira ulaz i kada je fokus u međuvremenu prešao na polje za ručni povrat Q ili u bilježnicu.

Za školsku probu ciljni je CPU 1214C AC/DC/RLY (6ES7214-1BG40-0XB0), FW V4.2. Word vježbe za aktualni profil usklađene su s izdanjem 0.55 i samostalnim R5 v2.1.

Za obnovu ovog paketa nakon promjene izvora ili zapisnika pokreni `python tools/build_v14_check.py`.

## Word laboratorijska vježba · 90 minuta

Učenički i nastavnički materijal za E-01, E-06 i E-11–E-13 (20 bodova) predviđa dva alternativna načina rada: lokalno programiranje u LAD-u/FBD-u u punom simulatoru 0.55 ili ručnu razmjenu I/Q i AI sa standardnim S7-PLCSIM V14 u Windows izdanjima. Uključuje svih 35 fizičkih stezaljki CPU 1214C AC/DC/RLY, prednje spojeve R5, analogne pragove i provjeru ponovnog START-a. Ne predstavlja potvrdu stvarne Siemensove integracije. Zasebna Word vježba ne mijenja bodovanje triju ugrađenih dvosata.

[Učenička vježba (Word)](TIA/PLC700_R5/PLC700_R5_V14_ucenicka_vjezba.docx) · [Nastavnička vježba (Word)](TIA/PLC700_R5/PLC700_R5_V14_nastavnicka_vjezba.docx) · [Oba dokumenta (ZIP)](downloads/PLC700_R5_Vjezbe_0.55.zip)

Materijali se preuzimaju zasebno; izvršne datoteke simulatora 0.55 i samostalnog R5 v2.1 nisu promijenjene.

## Profil TIA Portal V14

CPU 1214C AC/DC/RLY (6ES7214-1BG40-0XB0), firmware V4.2 uz odgovarajući servisni paket V14, STEP 7 Basic, standardni S7-PLCSIM V14 i WinCC Basic za KTP700 Basic PN (6AV2123-2GB03-0AX0). CPU ima 14 DI, 10 relejnih DO i dva integrirana AI. Panel R5 koristi osam DI, četiri međureleja i dva AI; ostali fizički I/O su rezerva. Napajanje CPU-a 230 V AC prikazuje se simbolički, a prednji krugovi rade na simuliranih 24 V DC.

[Konfiguracija i analogni primjeri](TIA/Analog/README.md) · [PLC oznake R5](TIA/PLC700_R5/PLC700_R5_PLC_oznake.csv) · [Windows CI](https://github.com/zljix/plcsimulator/actions). Standardni PLCSIM V14 ne koristi Advanced API. Lokalni .s7dcl predlošci nisu namijenjeni izravnom uvozu u V14; logiku treba nacrtati prema predlošku ili koristiti SCL izvore. Stvarno izvođenje u TIA V14 i PLCSIM V14 potrebno je potvrditi na instalaciji u školi.

`python tools/build_release.py` priprema TIA paket, njegovu ugrađenu kopiju i Windows x64 paket s istim HTML-om u izvršnoj datoteci. Verzija se čita iz `PANEL_VERSION`. Za samostalni HTML i TIA paket koristi `--web-only`. Na Windowsu izgradnja koristi .NET Framework, a na Linuxu Mono s referentnim profilom 4.0. Provjere su u `tests/classroom-panel.py` (Chromium ili Edge) i `tests/windows-panel-view.py` (Windows i Edge).

## Potpuni raspored fizičkih stezaljki u shemama postaja

U prikazu Shema spajanja i ožičenje ručnog panela, transportne trake, razvrstavanja, pješačkog semafora, pametne kuće i svih triju prometnih pokusa CPU 1214C prikazuje svih 35 stezaljki (X10:20, X11:3, X12:12). Korišteni priključci povezani su s uređajima, nekorišteni priključci ostaju vidljivi u istom simbolu CPU-a. U pokusu Radovi na cesti prikazane su dvije CPU jedinice, svaka s vlastitih 35 stezaljki. U načinu Spoji sam boja označava prisutnost signalnog vodiča, ne stanje bita. [Raspored i legenda](TIA/PLC700_R5/CPU1214C_stezaljke.md) · [CSV](TIA/PLC700_R5/CPU1214C_stezaljke.csv).

PLC-700 R5 i njegove postojeće prednje priključnice ostaju nepromijenjeni. Samostalni Windows v2.1 ostaje postojeće izdanje; verzija 0.55 odnosi se na web i puni Windows simulator.

Od 0.52 učenik na R5 može bilježiti očitanja i spremiti rad za predaju. Bilješke po pokusu preživljavaju osvježavanje kartice. Nastavnik na R5 odabire više projekata i uspoređuje stanja izlaza i trošila s referentnim projektom. Analogni monitor prikazuje vrijednosti i rezultat usporedbe. Ostale postaje prikazuju prednji raspored X10/X11 i X12, uz uklapanje cijele sheme.

[Prvi dvosat E-01 i E-06](https://zljix.github.io/plcsimulator/?pokus=e01&dvosat=1) uključuje dva dijagnostička slučaja, popravak, predaju i nastavnički ključ za 10 bodova. Oba slučaja automatski se uspoređuju s ispravnim E-06.

[Drugi dvosat o vremenskim funkcijama](https://zljix.github.io/plcsimulator/?pokus=e04&dvosat=2) povezuje E-04 (TON), E-05 (TOF) i E-08 (TP). [Treći dvosat o analognim ulazima](https://zljix.github.io/plcsimulator/?pokus=e11&dvosat=3) povezuje E-11, E-12 i E-13. Svaki dvosat traje 90 minuta i ima ključ za 10 bodova. Mjerni slijed reproducira zadane pobude na učenikovu programu i ožičenju. Učenik sprema očitanja u rad i predaje tri završna projekta po dvosatu. Nastavnik u skupnoj provjeri odabire završne zadatke pa može provjeriti svih šest datoteka odjednom. Predviđanja i zaključke boduje prema ključu u dvosatu.
