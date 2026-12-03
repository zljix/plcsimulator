# PLC simulator 0.41

[Otvori simulator](https://zljix.github.io/plcsimulator/) · [Pokreni E-01 u LAD-u](https://zljix.github.io/plcsimulator/?pokus=e01&uredi=lad) · [Otvori brojilo u FBD-u](https://zljix.github.io/plcsimulator/?pokus=e07&uredi=fbd) · [Windows x64](downloads/PLC_panel_S7-1200_G2_v0.41_Windows_x64.zip)

Početna postaja je PLC-700 R5 s CPU-om S7-1200 G2 1212C DC/DC/RLY, zaslonom MTP700 i 76 priključnica. Postavi S0 na 0 za izbor pokusa i prespajanje vodiča. Otvori **Programiraj · LAD / FBD** za izradu ili uređivanje mreža. Klikom na **Prenesi na panel** program se izvršava u lokalnom simulatoru. Uključi napajanje i S0. Pod **Prati sve mreže** možeš pratiti istu logiku u oba jezika.

Na postaji R5 odaberi **Cijeli zaslon** za rad izravno na prednjoj ploči. Tipkala, sklopke, priključnice i MTP700 ostaju aktivni. **Vrati radni prikaz** ili **Esc** vraća izbornike uz očuvanje pokusa, napajanja i ožičenja. Pri sljedećem uobičajenom otvaranju vraća se raspored panela. Za skrivanje alatnih traka preglednika nakon ponovnog pokretanja dostupan je gumb **Proširi na cijeli zaslon uređaja**.

Za prvi prijenos u TIA Portalu otvori upute uz gumb za povezivanje. Primjer E-06 vodi od izvora FB-a i poziva u OB1 do provjere START, STOP i H1. [Jedno računalo](https://zljix.github.io/plcsimulator/?upute=jedno) · [Dva računala](https://zljix.github.io/plcsimulator/?upute=dva)

Deset pokusa obuhvaća tipkalo i svjetiljku, upravljanje s dva mjesta, dozvolu uz krajnji prekidač, potvrdu prisutnosti metala, odgođeno gašenje, samodržanje, brojilo predmeta, impuls, alarm s potvrdom te senzore i signalizaciju. Svaki pokus ima ožičenje i zadatak za izmjenu. Spremljeni projekt .plcprog.json sadrži program, odabrani jezik i vodiče.

U izborniku su dostupni i ručni panel, transportna traka, razvrstavanje, prometni pokusi i pametna kuća. Windows izdanje podržava razmjenu I/Q s lokalnom instancom PLCSIM Advanced V8.0. [TIA i PLCSIM za prethodnih 15 pokusa](downloads/PLC_TIA_PLCSIM_0.36.zip)
