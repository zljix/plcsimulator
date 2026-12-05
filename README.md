# PLC simulator 0.49 · nastavni panel

[Oba Windows izdanja za preuzimanje](https://zljix.github.io/plcsimulator/windows-izdanja/)

**Windows R5 v2.1 za STEP 7 Basic V14** koristi klasični S7-1200 CPU 1212C DC/DC/Rly (6ES7212-1HE40-0XB0, FW V4.2) i KTP700 Basic PN. Učenički LAD/FBD izvršava se u standardnom S7-PLCSIM-u V14. Za rad s panelom veza ide kroz NetToPLCsim i pripremljeni DB100. ZIP sadrži aplikaciju, blokove za uvoz u TIA i pokuse START → H1 i P1 → H2. Zaslon izrađen u WinCC Basicu pokreće se u Siemensovoj HMI simulaciji. [Windows x64 za Basic V14](downloads/PLC700_R5_STEP7_Basic_V14_v2.1_Windows_x64.zip) · [Upute za jedno i dva računala](WindowsV2/Upute.txt)

Provjere za v2.1 pokreće `python WindowsV2/checks/run.py` uz paket python-snap7 2.0.2. Provjeravaju prednju ploču i S7 razmjenu s testnim poslužiteljem. Prevođenje izvora u TIA V14, povezivanje putem stvarnog NetToPLCsim-a, WinCC i rad na dva školska računala čekaju provjeru na Siemensovoj instalaciji. V12 nema simulaciju ove postaje. [Prethodni Windows v2.0 za G2 i Advanced V8.0](downloads/PLC700_R5_TIA_v2.0_Windows_x64.zip)

## Puni nastavni simulator 0.49

[Otvori simulator](https://zljix.github.io/plcsimulator/) · [Pokreni E-01 u LAD-u](https://zljix.github.io/plcsimulator/?pokus=e01&uredi=lad) · [Otvori brojilo u FBD-u](https://zljix.github.io/plcsimulator/?pokus=e07&uredi=fbd) · [Windows x64](downloads/PLC_panel_S7-1200_G2_v0.49_Windows_x64.zip)

Početna postaja je PLC-700 R5 s CPU-om S7-1200 G2 1212C DC/DC/RLY, zaslonom MTP700 i 76 priključnica. Postavi S0 na 0 za izbor pokusa i prespajanje vodiča. Otvori **Programiraj · LAD / FBD** za izradu ili uređivanje mreža. Klikom na **Prenesi u lokalni PLC** program se izvršava u lokalnom simulatoru. Uključi napajanje i S0. Pod **Prati sve mreže** možeš pratiti istu logiku u oba jezika.

Na postaji R5 odaberi **Cijeli zaslon** za rad izravno na prednjoj ploči. Tipkala, sklopke, priključnice i MTP700 ostaju aktivni. **Vrati radni prikaz** ili **Esc** vraća izbornike uz očuvanje pokusa, napajanja i ožičenja. Pri sljedećem uobičajenom otvaranju vraća se raspored panela. Za skrivanje alatnih traka preglednika nakon ponovnog pokretanja dostupan je gumb **Proširi na cijeli zaslon uređaja**.

Za prvi prijenos u TIA Portalu otvori upute uz gumb za povezivanje. Primjer E-06 vodi od izvora FB-a i poziva u OB1 do provjere START, STOP i H1. [Jedno računalo](https://zljix.github.io/plcsimulator/?upute=jedno) · [Dva računala](https://zljix.github.io/plcsimulator/?upute=dva)

R5 otvara E-01 s isključenim napajanjem. Učenik predviđa rezultat, uključuje panel i S0, mijenja jedan signal i uspoređuje naredbu PLC-a sa stanjem stvarno spojenog trošila. Prvi dvosat povezuje E-01 i E-06. E-01–E-09 obuhvaćaju tipkala, sklopke, vremenske funkcije, samodržanje, brojilo i alarm. **E-10 · Senzori i signalizacija** zadržava stari identifikator `sensors` i prihvaća poveznicu `?pokus=e10`. E-11–E-13 uvode analogne ulaze. Na manjem zaslonu odabir postaje, pokus i očitanja dolaze prije crteža. P1 i P2 mogu se ugađati za 0,1 V.

**Prati sve mreže** prikazuje LAD ili FBD. Odabirom naslova povećava se pojedinačna mreža uz pregled cijelog programa. U radovima na cesti odabir PLC-a A ili PLC-a B mijenja i pregled i povećanu mrežu.

Uređivač sprema lokalni `.plcprog.json` s logikom, jezikom, vodičima i polaznim pokusom. Analogni projekti uključuju tablicu adresa i naziv izvornog TIA primjera. Gumb za SCL preuzima polazni blok. Za ispitivanje izmijenjene učeničke logike u TIA Portalu izmjenu treba provesti i u TIA bloku. Oba mjesta za preuzimanje TIA paketa rade i bez interneta u datoteci Panel.html.

U pokusu **Radovi na cesti** svaki kraj suženja ima svoj PLC i semafor. PLC A preko simulirane Wi-Fi veze predaje dozvolu PLC-u B. PLC B potvrđuje kraj svojeg prolaza. Svaki PLC uključuje zeleno 285 s, žuto 3 s pa crveno 12 s radi pražnjenja suženja. Početak pokusa i povratak veze uključuju 12 s zajedničkog crvenog. U **Poruke između PLC-ova** možeš očitati predajni bit i vrijeme posljednje dozvole ili potvrde. Shema prikazuje lokalne izlaze obiju CPU. U LAD prikazu biraš program PLC-a A ili PLC-a B. [Otvori radove na cesti](https://zljix.github.io/plcsimulator/?pokus=radovi)

U Windows izdanju za taj pokus odaberi dvije lokalne instance PLCSIM Advanced. Svaka izvršava vlastiti FB, a Windows aplikacija simulira bežični most. Upute i oba bloka nalaze se u mapi `works` TIA paketa.

U izborniku su dostupni i ručni panel, transportna traka, razvrstavanje, prometni pokusi i pametna kuća. Windows izdanje podržava razmjenu I/Q s lokalnom instancom PLCSIM Advanced V8.0. [LAD programi i upute za TIA Portal i PLCSIM](downloads/PLC_TIA_PLCSIM_0.49.zip)

U polju **Analogni ulazi** potenciometar P1 podešava AI0, a P2 podešava AI1. Svaka skala ide od 0 do 10 V. Sklopka S0 nalazi se u sredini polja **Radna grana**, iznad potenciometara. Na MTP700 u prikazu Ulazi i izlazi očitava se 0–27648. S0 uključuje napajanje potenciometara.

Pri povlačenju preko neoznačenog donjeg dijela potenciometar ostaje na istom kraju skale. Za precizno ugađanje koriste se strelice (0,1 V) ili Page Up / Page Down (1 V).

P1 i P2 imaju tri lokalna pokusa u izborniku **Pokus i program**. E-11 ispituje prag od 5 V, E-12 uspoređuje mjerenje i zadanu vrijednost, a E-13 ispituje naponski prozor. Kontakti %I1.0–%I1.3 predstavljaju rezultate usporedbi u simulatoru. Windows pokretač bira digitalni ili analogni protokol prema programu na panelu.

## Analogni most i provjere

[Primjeri E-11–E-13 i konfiguracija](TIA/Analog/README.md) · [Windows CI](https://github.com/zljix/plcsimulator/actions). Most prenosi %IW64, %IW66 i %I1.4. Lokalni pomoćni kontakti %I1.0–%I1.3 predstavljaju usporedbe. Standardni PLCSIM koristi SIM tablicu, a Windows pokretač s Advancedom razmjenjuje I/Q s virtualnom CPU na istom računalu. Kompilacija u STEP 7, stvarna razmjena s Advancedom i rad na dva računala čekaju provjeru na Siemensovoj instalaciji.

`python tools/build_release.py` priprema TIA paket, njegovu ugrađenu kopiju i Windows x64 paket s istim HTML-om u izvršnoj datoteci. Verzija se čita iz `PANEL_VERSION`. Za samostalni HTML i TIA paket koristi `--web-only`. Na Windowsu izgradnja koristi .NET Framework, a na Linuxu Mono s referentnim profilom 4.0. Provjere su u `tests/classroom-panel.py` (Chromium ili Edge) i `tests/windows-panel-view.py` (Windows i Edge).
