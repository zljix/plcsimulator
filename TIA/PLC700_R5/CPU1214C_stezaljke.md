# Fizičke stezaljke CPU 1214C AC/DC/RLY na shemama drugih postaja

CPU 6ES7214-1BG40-0XB0, Siemens S7-1200, X10 (20), X11 (3), X12 (12), ukupno 35. Adresiranje DI/DQ od bajta 0, AI od riječi 64. Izvor: https://docs.tia.siemens.cloud/r/simatic_s7_1200_manual_collection_eses_20/technical-specifications/cpu-1214c/cpu-1214c-wiring-diagrams?contentId=p3odk09gwpNfer9jMauCJg (tablica 2). 

Sve stezaljke prikazane su u simbolu CPU-a na zajedničkoj shemi ostalih postaja. Korišteni fizički priključci imaju odgovarajuće vodove; nekorišteni su sivi, bez poljskog voda. U načinu Spoji sam stanje stezaljke prati prisutnost signalnog voda. Zajedničke stezaljke su prikazane prema korištenim grupama. 230 V AC prikazuje se samo simbolički, poljski krugovi modelirani su s vanjskim izvorom 24 V DC; X10:4/5 je izlaz internog senzorskog izvora, ne ulaz napajanja. VIRTUALNO u radovima na cesti znači komunikacijski bit, ne fizičko ožičenje. Proizvođač preporučuje kratko spajanje neiskorištenih analognih ulaza; shema je nastavni model, ne izvedbeni nacrt mrežnog napajanja.

PLC-700 R5 (76 prednjih priključnica), njegova vježba ožičenja i samostalna Windows aplikacija v2.1 ostaju nepromijenjeni. Ova dorada obuhvaća web i puni Windows simulator 0.51; ne mijenja logiku programa, TIA profil ili SIM postupak.
