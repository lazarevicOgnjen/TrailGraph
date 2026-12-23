TrailGraph je veb aplikacija za planiranje i deljenje planinarskih ruta. Na interaktivnoj mapi korisnik može da pronađe najbržu, najkraću ili najlakšu putanju, isplanira kružnu turu i proveri koje su staze zatvorene.

## Pokretanje

Potrebni su Docker sa dodatkom Docker Compose V2 i slobodni portovi `5000`, `7474` i `7687`. Na Windowsu je dovoljno pokrenuti Docker Desktop. Internet je potreban za prvo preuzimanje zavisnosti i za prikaz mape.

1. Klonirajte repozitorijum ili preuzmite i raspakujte ZIP arhivu.
2. Otvorite terminal u folderu u kojem se nalazi [docker-compose.yaml](docker-compose.yaml).
3. Pokrenite sledeću komandu.

   ```sh
   docker compose up --build -d
   ```

4. Sačekajte da se baza inicijalizuje, pa otvorite **[TrailGraph](http://localhost:5000)**.

Docker pokreće Neo4j 5 sa dodacima Graph Data Science i APOC, izvršava [seed.cypher](seed.cypher) i zatim pokreće ASP.NET Core API. Backend koristi .NET 10 i servira frontend iz foldera [Backend/wwwroot](Backend/wwwroot). Sve komponente se pokreću jednom komandom.

## Provera rada

Na adresi [http://localhost:5000/api/health](http://localhost:5000/api/health) očekuje se sledeći odgovor nakon prve inicijalizacije prazne baze.

```json
{"status":"ok","pointsCount":42}
```

Za proveru planera **nije potrebna prijava**. U kartici **Planer** izaberite **Kružna tura** i unesite sledeće vrednosti.

| Polje | Vrednost |
| --- | --- |
| Početna tačka | Babin zub |
| Kroz tačku / cilj | Prilepski vrh |
| Kriterijum | Najbrža (vreme) |
| Maks. težina | Bez ograničenja |

Kliknite na **Izračunaj rutu**. Sa početnim podacima rezultat je kružna tura od **8,75 km** u trajanju od **3 h 53 min**, bez ponavljanja staza.

## Korisnički nalozi

Za objavu i ocenjivanje ruta izaberite **Prijava → Registracija**. Unesite korisničko ime od 3 do 60 znakova i lozinku od 8 do 128 znakova. Nakon registracije automatski ste prijavljeni. Samo autor može da izmeni ili obriše svoju rutu.

Početni nalozi `ilija`, `ana` i `marko` nemaju unapred postavljene lozinke. Ako želite da se prijavite kao autor neke od početnih ruta, dok aplikacija radi pokrenite komandu za željeni nalog i dvaput unesite novu lozinku.

```sh
docker compose exec backend dotnet TrailGraph.dll --set-password ilija
```

## Pregled grafa u Neo4j

Otvorite [Neo4j Browser](http://localhost:7474). Za lokalnu bazu koristite adresu `bolt://localhost:7687`, korisničko ime `neo4j` i lozinku `trailgraph123`. Ovi podaci služe samo za pristup lokalnoj bazi.

Čvorovi `Point` predstavljaju planinarske tačke, a veze `TRAIL` staze između njih. Veza `VIA` sa svojstvom `seq` čuva redosled tačaka na ruti. Korisnici su povezani sa rutama vezama `CREATED` i `RATED`. Sledeći Cypher upit prikazuje autora i tačke početne rute na Midžor.

```cypher
MATCH (u:User)-[:CREATED]->(r:Route {id: 'route-midzor-klasik'})
MATCH (r)-[v:VIA]->(p:Point)
RETURN u.username AS autor, r.name AS ruta, v.seq AS redosled, p.name AS tacka
ORDER BY redosled;
```

## Status servisa i zaustavljanje

Ako aplikacija još nije dostupna, proverite stanje servisa i njihove poruke.

```sh
docker compose ps -a
docker compose logs neo4j neo4j-seed backend
```

Servis `neo4j-seed` završava rad nakon učitavanja podataka. Status `Exited (0)` označava uspešno izvršavanje. Servisi `neo4j` i `backend` ostaju aktivni.

Za zaustavljanje uz očuvanje podataka pokrenite sledeću komandu.

```sh
docker compose down
```

Podaci se čuvaju u Docker volumenu `neo4j_data`. Ponovno pokretanje sa istim volumenom čuva izmene. Opcija `-v` briše volumene i podatke iz baze.
