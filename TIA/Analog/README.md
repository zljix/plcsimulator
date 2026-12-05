# E-11–E-13 · integrirani analogni ulazi CPU 1214C

CPU Siemens SIMATIC S7-1200 1214C AC/DC/RLY (6ES7214-1BG40-0XB0), firmware V4.2 (odgovarajući servisni paket TIA V14), STEP 7 Basic V14, standardni S7-PLCSIM V14, HMI KTP700 Basic PN / WinCC Basic V14.
CPU: 14 DI, 10 relejnih DO, 2 integrirana AI 0–10 V. R5 ima 8 dostupnih DI, 4 zasebna suha kontakta međureleja i 2 AI. Ostali CPU I/O su rezerva. Napajanje CPU-a 230 V AC je simbolički prikaz; svi upravljački krugovi prednje ploče simuliraju 24 V DC.
DI: %I0.0–%I0.7 = X10:7–14; Q: %Q0.0–%Q0.3 = X12:2–5 (naredbe međurelejima). AI: %IW64 i %IW66, X11:2 i X11:3; %I1.4 (X10:19) je zasebna ručna dozvola S0 u SIM tablici. Potvrdi adresiranje u konfiguraciji uređaja.

U TIA dodaj SCL kao external source, Generate blocks, pozovi FB u OB1 s instancijskim DB, spoji svih pet parametara na oznake iz CSV. U LAD/FBD ručno napravi usporedbe INT: E11 H1=AI_Enable AND AI0>=13824; E12 H1=AI_Enable AND AI0>=AI1; E13 H1=AI_Enable AND AI0>=6912 AND AI0<20736; H2=AI_Enable AND AI0>=20736. E11/E12 H2=FALSE. U TIA Portalu dodaj CPU i pripremi LAD/FBD prema prikazanom predlošku ili SCL izvor. .s7dcl datoteke su lokalni predlošci, ne izravan uvoz u TIA V14. Za FB dodaj poziv iz OB1 i instancijski DB. Prevedi program, pokreni standardni PLCSIM V14, učitaj program i postavi RUN. Otvori SIM tablicu i ručno dodaj potrebne I/Q adrese (BOOL) i IW adrese (INT).
U R5 uključi ručni način dok je S0 na 0, uključi napajanje i S0, očitaj ili snimi ulaze, prepiši u SIM tablicu, očitaj Q izlaze i ručno ih označi na panelu. Ponovi nakon promjene ulaza. Nema automatske razmjene niti izravnog preuzimanja programa na panel. Na dva računala TIA i PLCSIM rade zajedno na računalu A, panel na B; vrijednosti prenosiš ručno. Lokalni simulator bez TIA Portala ostaje dostupan u punom izdanju i webu.
Za analogne ulaze raspon 0–10 V odgovara INT 0–27648 (5 V = 13824); pri S0=0 ulazi i dozvola su nula. U lokalnim primjerima %I1.0–%I1.3 su virtualni rezultati analognih usporedbi, a ne fizički analogni kanali.

U TIA V14 kompilaciju SCL-a i izvođenje na Siemensovoj instalaciji treba zasebno potvrditi. Ne koristi na stvarnom stroju.
