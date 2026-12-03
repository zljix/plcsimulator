# PLC simulator 0.48 · eksperimentalni analogni most

[Otvori simulator](https://zljix.github.io/plcsimulator/) · [Pokreni E-01 u LAD-u](https://zljix.github.io/plcsimulator/?pokus=e01&uredi=lad) · [Otvori brojilo u FBD-u](https://zljix.github.io/plcsimulator/?pokus=e07&uredi=fbd) · [Windows x64](downloads/PLC_panel_S7-1200_G2_v0.47_Windows_x64.zip)

Početna postaja je PLC-700 R5 s CPU-om S7-1200 G2 1212C DC/DC/RLY, zaslonom MTP700 i 76 priključnica. Postavi S0 na 0 za izbor pokusa i prespajanje vodiča. Otvori **Programiraj · LAD / FBD** za izradu ili uređivanje mreža. Klikom na **Prenesi na panel** program se izvršava u lokalnom simulatoru. Uključi napajanje i S0. Pod **Prati sve mreže** možeš pratiti istu logiku u oba jezika.

Na postaji R5 odaberi **Cijeli zaslon** za rad izravno na prednjoj ploči. Tipkala, sklopke, priključnice i MTP700 ostaju aktivni. **Vrati radni prikaz** ili **Esc** vraća izbornike uz očuvanje pokusa, napajanja i ožičenja. Pri sljedećem uobičajenom otvaranju vraća se raspored panela. Za skrivanje alatnih traka preglednika nakon ponovnog pokretanja dostupan je gumb **Proširi na cijeli zaslon uređaja**.

Za prvi prijenos u TIA Portalu otvori upute uz gumb za povezivanje. Primjer E-06 vodi od izvora FB-a i poziva u OB1 do provjere START, STOP i H1. [Jedno računalo](https://zljix.github.io/plcsimulator/?upute=jedno) · [Dva računala](https://zljix.github.io/plcsimulator/?upute=dva)

Deset pokusa obuhvaća tipkalo i svjetiljku, upravljanje s dva mjesta, dozvolu uz krajnji prekidač, potvrdu prisutnosti metala, odgođeno gašenje, samodržanje, brojilo predmeta, impuls, alarm s potvrdom te senzore i signalizaciju. Svaki pokus ima ožičenje i zadatak za izmjenu. Spremljeni projekt .plcprog.json sadrži program, odabrani jezik i vodiče.

U pokusu **Radovi na cesti** svaki kraj suženja ima svoj PLC i semafor. PLC A preko simulirane Wi-Fi veze predaje dozvolu PLC-u B. PLC B potvrđuje kraj svojeg prolaza. Svaki PLC uključuje zeleno 285 s, žuto 3 s pa crveno 12 s radi pražnjenja suženja. Početak pokusa i povratak veze uključuju 12 s zajedničkog crvenog. U **Poruke između PLC-ova** možeš očitati predajni bit i vrijeme posljednje dozvole ili potvrde. Shema prikazuje lokalne izlaze obiju CPU. U LAD prikazu biraš program PLC-a A ili PLC-a B. [Otvori radove na cesti](https://zljix.github.io/plcsimulator/?pokus=radovi)

U Windows izdanju za taj pokus odaberi dvije lokalne instance PLCSIM Advanced. Svaka izvršava vlastiti FB, a Windows aplikacija simulira bežični most. Upute i oba bloka nalaze se u mapi `works` TIA paketa.

U izborniku su dostupni i ručni panel, transportna traka, razvrstavanje, prometni pokusi i pametna kuća. Windows izdanje podržava razmjenu I/Q s lokalnom instancom PLCSIM Advanced V8.0. [LAD programi i upute za TIA Portal i PLCSIM](downloads/PLC_TIA_PLCSIM_0.42.zip)

U polju **Analogni ulazi** potenciometar P1 podešava AI0, a P2 podešava AI1. Svaka skala ide od 0 do 10 V. Sklopka S0 nalazi se u sredini polja **Radna grana**, iznad potenciometara. Na MTP700 u prikazu U / I očitava se 0–27648. S0 uključuje napajanje potenciometara.

Pri povlačenju preko neoznačenog donjeg dijela potenciometar ostaje na istom kraju skale. Za precizno ugađanje koriste se strelice (0,1 V) ili Page Up / Page Down (1 V).

P1 i P2 imaju tri lokalna pokusa u izborniku **Pokus i program**. E-11 ispituje prag od 5 V, E-12 uspoređuje mjerenje i zadanu vrijednost, a E-13 ispituje naponski prozor. Kontakti %I1.0–%I1.3 predstavljaju rezultate usporedbi u simulatoru. Windows 0.47 prenosi digitalne ulaze I0; 0.48 uvodi zasebni analogni protokol.

## Analogni most 0.48

[Primjeri E-11–E-13 i konfiguracija](TIA/Analog/README.md) · [Windows CI](https://github.com/zljix/plcsimulator/actions). Gornji Windows ZIP ostaje 0.47 dok CI ne izgradi i ne provjeri 0.48. Siemens integracija nije izvedena. C# zakrpa i postupak izgradnje: `tests/build-048.py`. Novi most prenosi %IW64, %IW66 i %I1.4; lokalni pomoćni kontakti %I1.0–3 nisu analogne TIA oznake.
