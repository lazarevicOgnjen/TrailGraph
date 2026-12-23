// ============================================================
// 1. OGRANIČENJA I INDEKSI
// ============================================================
CREATE CONSTRAINT point_id_unique IF NOT EXISTS FOR (p:Point) REQUIRE p.id IS UNIQUE;
CREATE CONSTRAINT user_id_unique IF NOT EXISTS FOR (u:User) REQUIRE u.id IS UNIQUE;
CREATE CONSTRAINT user_username_unique IF NOT EXISTS FOR (u:User) REQUIRE u.username IS UNIQUE;
CREATE CONSTRAINT route_id_unique IF NOT EXISTS FOR (r:Route) REQUIRE r.id IS UNIQUE;

CREATE INDEX point_name_idx IF NOT EXISTS FOR (p:Point) ON (p.name);
CREATE INDEX point_mountain_idx IF NOT EXISTS FOR (p:Point) ON (p.mountain);
CREATE POINT INDEX point_location_idx IF NOT EXISTS FOR (p:Point) ON (p.location);

// Jedna transakcija za sve primere. Preskoči i stare baze bez oznake
// inicijalizacije ako već imaju korisnike, tačke ili rute.
CREATE CONSTRAINT trailgraph_seed_id IF NOT EXISTS FOR (s:TrailGraphSeed) REQUIRE s.id IS UNIQUE;
WITH EXISTS { MATCH (n) WHERE n:User OR n:Point OR n:Route } AS existingData
MERGE (seed:TrailGraphSeed {id: 'demo-v1'})
ON CREATE SET seed.applied = existingData
WITH seed WHERE seed.applied = false

// ============================================================
// 2. KORISNICI
// ============================================================
CALL {
  UNWIND [
    {id: 'u1', username: 'ilija',  displayName: 'Ilija Petrović'},
    {id: 'u2', username: 'ana',    displayName: 'Ana Jovanović'},
    {id: 'u3', username: 'marko',  displayName: 'Marko Nikolić'}
  ] AS row
  MERGE (u:User {id: row.id})
  SET u.username = row.username,
      u.displayName = row.displayName
}

// ============================================================
// 3. PLANINSKE TAČKE
// ============================================================
CALL {
  UNWIND [
    {id: 'dom-babin-zub',     name: 'Planinarski dom Babin zub', type: 'HUT',      mountain: 'Stara planina', lat: 43.3762, lon: 22.6258, elevation: 1580},
    {id: 'babin-zub',         name: 'Babin zub',                 type: 'SUMMIT',   mountain: 'Stara planina', lat: 43.3735, lon: 22.6335, elevation: 1758},
    {id: 'sp-izvor-jabucko',  name: 'Izvor Jabučko ravnište',    type: 'SPRING',   mountain: 'Stara planina', lat: 43.3788, lon: 22.6195, elevation: 1510},
    {id: 'sp-raskrsnica-01',  name: 'Raskrsnica Babin zub',      type: 'JUNCTION', mountain: 'Stara planina', lat: 43.3792, lon: 22.6318, elevation: 1620},
    {id: 'sp-sedlo-ploce',    name: 'Sedlo Ploče',               type: 'SADDLE',   mountain: 'Stara planina', lat: 43.3712, lon: 22.6410, elevation: 1680},
    {id: 'sp-raskrsnica-02',  name: 'Raskrsnica Žarkova čuka',   type: 'JUNCTION', mountain: 'Stara planina', lat: 43.3828, lon: 22.6415, elevation: 1730},
    {id: 'sp-zarkova-cuka',   name: 'Žarkova čuka',              type: 'SUMMIT',   mountain: 'Stara planina', lat: 43.3855, lon: 22.6480, elevation: 1848},
    {id: 'sp-izvor-studenac', name: 'Izvor Studenac',            type: 'SPRING',   mountain: 'Stara planina', lat: 43.3765, lon: 22.6495, elevation: 1690},
    {id: 'sp-raskrsnica-03',  name: 'Raskrsnica Prilepski vrh',  type: 'JUNCTION', mountain: 'Stara planina', lat: 43.3880, lon: 22.6565, elevation: 1830},
    {id: 'sp-prilepski-vrh',  name: 'Prilepski vrh',             type: 'SUMMIT',   mountain: 'Stara planina', lat: 43.3910, lon: 22.6620, elevation: 1906},
    {id: 'sp-sedlo-tupanar',  name: 'Sedlo Tupanar',             type: 'SADDLE',   mountain: 'Stara planina', lat: 43.3818, lon: 22.6590, elevation: 1790},
    {id: 'sp-tupanar',        name: 'Tupanar',                   type: 'SUMMIT',   mountain: 'Stara planina', lat: 43.3862, lon: 22.6685, elevation: 1955},
    {id: 'sp-izvor-midzor',   name: 'Izvor ispod Midžora',       type: 'SPRING',   mountain: 'Stara planina', lat: 43.3905, lon: 22.6745, elevation: 1940},
    {id: 'sp-raskrsnica-04',  name: 'Raskrsnica pod Midžorom',   type: 'JUNCTION', mountain: 'Stara planina', lat: 43.3932, lon: 22.6710, elevation: 2010},
    {id: 'midzor',            name: 'Midžor',                    type: 'SUMMIT',   mountain: 'Stara planina', lat: 43.3952, lon: 22.6812, elevation: 2169},
    {id: 'sp-sedlo-granica',  name: 'Granično sedlo',            type: 'SADDLE',   mountain: 'Stara planina', lat: 43.3895, lon: 22.6855, elevation: 2030},
    {id: 'sp-raskrsnica-05',  name: 'Raskrsnica Dupljak',        type: 'JUNCTION', mountain: 'Stara planina', lat: 43.3825, lon: 22.6775, elevation: 1910},
    {id: 'sp-dupljak',        name: 'Dupljak',                   type: 'SUMMIT',   mountain: 'Stara planina', lat: 43.3785, lon: 22.6830, elevation: 2032},
    {id: 'sp-tri-cuke',       name: 'Tri čuke',                  type: 'SUMMIT',   mountain: 'Stara planina', lat: 43.3685, lon: 22.6940, elevation: 1937},
    {id: 'sp-dom-topli-do',   name: 'Dom Topli Do',              type: 'HUT',      mountain: 'Stara planina', lat: 43.3560, lon: 22.6635, elevation: 1380},
    {id: 'sp-raskrsnica-06',  name: 'Raskrsnica Rekitska',       type: 'JUNCTION', mountain: 'Stara planina', lat: 43.3680, lon: 22.6565, elevation: 1560},
    {id: 'sp-izvor-rekitska', name: 'Izvor Rekitska',            type: 'SPRING',   mountain: 'Stara planina', lat: 43.3625, lon: 22.6605, elevation: 1460},
    {id: 'rtanj-dom',              name: 'Dom pod Rtnjem',      type: 'HUT',      mountain: 'Rtanj', lat: 43.7515, lon: 21.8965, elevation: 620},
    {id: 'rtanj-raskrsnica-jug',   name: 'Južna raskrsnica',    type: 'JUNCTION', mountain: 'Rtanj', lat: 43.7580, lon: 21.8950, elevation: 790},
    {id: 'rtanj-izvor-golas',      name: 'Izvor Golaš',         type: 'SPRING',   mountain: 'Rtanj', lat: 43.7625, lon: 21.8860, elevation: 910},
    {id: 'rtanj-tomica-koliba',    name: 'Tomića koliba',       type: 'HUT',      mountain: 'Rtanj', lat: 43.7665, lon: 21.8995, elevation: 1080},
    {id: 'rtanj-sedlo-jug',        name: 'Južno sedlo',         type: 'SADDLE',   mountain: 'Rtanj', lat: 43.7705, lon: 21.8915, elevation: 1270},
    {id: 'rtanj-siljak',           name: 'Šiljak',              type: 'SUMMIT',   mountain: 'Rtanj', lat: 43.7761, lon: 21.8933, elevation: 1565},
    {id: 'rtanj-sever-raskrsnica', name: 'Severna raskrsnica',  type: 'JUNCTION', mountain: 'Rtanj', lat: 43.7825, lon: 21.8960, elevation: 1210},
    {id: 'rtanj-baba',             name: 'Vrh Baba',            type: 'SUMMIT',   mountain: 'Rtanj', lat: 43.7740, lon: 21.8780, elevation: 1290},
    {id: 'rtanj-sedlo-zapad',      name: 'Zapadno sedlo',       type: 'SADDLE',   mountain: 'Rtanj', lat: 43.7690, lon: 21.8825, elevation: 1140},
    {id: 'rtanj-vidikovac-sever',  name: 'Severni vidikovac',   type: 'OTHER',    mountain: 'Rtanj', lat: 43.7880, lon: 21.9010, elevation: 1020},
    {id: 'tara-dom-mitrovac',   name: 'Planinarski dom Mitrovac', type: 'HUT',      mountain: 'Tara', lat: 43.9192, lon: 19.4235, elevation: 1080},
    {id: 'tara-raskrsnica-01',  name: 'Raskrsnica Crveni potok',  type: 'JUNCTION', mountain: 'Tara', lat: 43.9245, lon: 19.4180, elevation: 1095},
    {id: 'tara-izvor-ladjevac', name: 'Izvor Lađevac',            type: 'SPRING',   mountain: 'Tara', lat: 43.9210, lon: 19.4110, elevation: 1020},
    {id: 'tara-sedlo-tepih',    name: 'Tepih livada',             type: 'SADDLE',   mountain: 'Tara', lat: 43.9285, lon: 19.4115, elevation: 1070},
    {id: 'tara-raskrsnica-02',  name: 'Raskrsnica Banjska',       type: 'JUNCTION', mountain: 'Tara', lat: 43.9380, lon: 19.4095, elevation: 1060},
    {id: 'tara-banjska-stena',  name: 'Banjska stena',            type: 'SUMMIT',   mountain: 'Tara', lat: 43.9502, lon: 19.4042, elevation: 1065},
    {id: 'tara-kozji-rid',      name: 'Kozji rid',                type: 'SUMMIT',   mountain: 'Tara', lat: 43.9355, lon: 19.4260, elevation: 1591},
    {id: 'tara-raskrsnica-03',  name: 'Raskrsnica Kaluđerske',    type: 'JUNCTION', mountain: 'Tara', lat: 43.9275, lon: 19.4310, elevation: 1240},
    {id: 'tara-zboriste',       name: 'Zborište',                 type: 'SUMMIT',   mountain: 'Tara', lat: 43.9165, lon: 19.4420, elevation: 1544},
    {id: 'tara-izvor-mita',     name: 'Izvor pod Zborištem',      type: 'SPRING',   mountain: 'Tara', lat: 43.9150, lon: 19.4325, elevation: 1210}
  ] AS row
  MERGE (p:Point {id: row.id})
  SET p.name = row.name,
      p.type = row.type,
      p.mountain = row.mountain,
      p.location = point({longitude: row.lon, latitude: row.lat}),
      p.elevation = row.elevation
}

// ============================================================
// 4. STAZE
// ============================================================
CALL {
  UNWIND [
    {id: 't-sp-01', from: 'dom-babin-zub',     to: 'sp-izvor-jabucko',  difficulty: 1, status: 'OPEN'},
    {id: 't-sp-02', from: 'sp-izvor-jabucko',  to: 'sp-raskrsnica-01',  difficulty: 1, status: 'OPEN'},
    {id: 't-sp-03', from: 'dom-babin-zub',     to: 'sp-raskrsnica-01',  difficulty: 2, status: 'OPEN'},
    {id: 't-sp-04', from: 'dom-babin-zub',     to: 'babin-zub',         difficulty: 3, status: 'OPEN'},
    {id: 't-sp-05', from: 'babin-zub',         to: 'sp-raskrsnica-01',  difficulty: 2, status: 'OPEN'},
    {id: 't-sp-06', from: 'babin-zub',         to: 'sp-sedlo-ploce',    difficulty: 2, status: 'OPEN'},
    {id: 't-sp-07', from: 'sp-sedlo-ploce',    to: 'sp-izvor-studenac', difficulty: 1, status: 'OPEN'},
    {id: 't-sp-08', from: 'sp-raskrsnica-01',  to: 'sp-raskrsnica-02',  difficulty: 2, status: 'OPEN'},
    {id: 't-sp-09', from: 'sp-raskrsnica-02',  to: 'sp-izvor-studenac', difficulty: 2, status: 'OPEN'},
    {id: 't-sp-10', from: 'sp-raskrsnica-02',  to: 'sp-zarkova-cuka',   difficulty: 4, status: 'OPEN'},
    {id: 't-sp-11', from: 'sp-zarkova-cuka',   to: 'sp-raskrsnica-03',  difficulty: 5, status: 'OPEN'},
    {id: 't-sp-12', from: 'sp-raskrsnica-03',  to: 'sp-prilepski-vrh',  difficulty: 4, status: 'OPEN'},
    {id: 't-sp-13', from: 'sp-prilepski-vrh',  to: 'sp-raskrsnica-04',  difficulty: 4, status: 'OPEN'},
    {id: 't-sp-14', from: 'sp-raskrsnica-04',  to: 'midzor',            difficulty: 4, status: 'OPEN'},
    {id: 't-sp-15', from: 'sp-izvor-studenac', to: 'sp-sedlo-tupanar',  difficulty: 2, status: 'OPEN'},
    {id: 't-sp-16', from: 'sp-sedlo-tupanar',  to: 'sp-raskrsnica-03',  difficulty: 2, status: 'OPEN'},
    {id: 't-sp-17', from: 'sp-sedlo-tupanar',  to: 'sp-tupanar',        difficulty: 2, status: 'OPEN'},
    {id: 't-sp-18', from: 'sp-tupanar',        to: 'sp-izvor-midzor',   difficulty: 2, status: 'OPEN'},
    {id: 't-sp-19', from: 'sp-izvor-midzor',   to: 'sp-raskrsnica-04',  difficulty: 2, status: 'OPEN'},
    {id: 't-sp-20', from: 'sp-izvor-midzor',   to: 'midzor',            difficulty: 2, status: 'OPEN'},
    {id: 't-sp-21', from: 'midzor',            to: 'sp-sedlo-granica',  difficulty: 3, status: 'OPEN'},
    {id: 't-sp-22', from: 'sp-sedlo-granica',  to: 'sp-raskrsnica-05',  difficulty: 2, status: 'OPEN'},
    {id: 't-sp-23', from: 'sp-tupanar',        to: 'sp-raskrsnica-05',  difficulty: 2, status: 'OPEN'},
    {id: 't-sp-24', from: 'sp-raskrsnica-05',  to: 'sp-dupljak',        difficulty: 3, status: 'OPEN'},
    {id: 't-sp-25', from: 'sp-dupljak',        to: 'sp-tri-cuke',       difficulty: 4, status: 'OPEN'},
    {id: 't-sp-26', from: 'sp-sedlo-ploce',    to: 'sp-raskrsnica-06',  difficulty: 2, status: 'OPEN'},
    {id: 't-sp-27', from: 'sp-sedlo-tupanar',  to: 'sp-raskrsnica-06',  difficulty: 2, status: 'OPEN'},
    {id: 't-sp-28', from: 'sp-raskrsnica-06',  to: 'sp-izvor-rekitska', difficulty: 1, status: 'OPEN'},
    {id: 't-sp-29', from: 'sp-izvor-rekitska', to: 'sp-dom-topli-do',   difficulty: 1, status: 'OPEN'},
    {id: 't-sp-30', from: 'sp-zarkova-cuka',   to: 'sp-sedlo-tupanar',  difficulty: 4, status: 'CLOSED'},
    {id: 't-rt-01', from: 'rtanj-dom',              to: 'rtanj-raskrsnica-jug',   difficulty: 1, status: 'OPEN'},
    {id: 't-rt-02', from: 'rtanj-raskrsnica-jug',   to: 'rtanj-izvor-golas',      difficulty: 2, status: 'OPEN'},
    {id: 't-rt-03', from: 'rtanj-raskrsnica-jug',   to: 'rtanj-tomica-koliba',    difficulty: 3, status: 'OPEN'},
    {id: 't-rt-04', from: 'rtanj-izvor-golas',      to: 'rtanj-sedlo-jug',        difficulty: 2, status: 'OPEN'},
    {id: 't-rt-05', from: 'rtanj-tomica-koliba',    to: 'rtanj-sedlo-jug',        difficulty: 3, status: 'OPEN'},
    {id: 't-rt-06', from: 'rtanj-sedlo-jug',        to: 'rtanj-siljak',           difficulty: 3, status: 'OPEN'},
    {id: 't-rt-07', from: 'rtanj-tomica-koliba',    to: 'rtanj-siljak',           difficulty: 5, status: 'OPEN'},
    {id: 't-rt-08', from: 'rtanj-izvor-golas',      to: 'rtanj-sedlo-zapad',      difficulty: 2, status: 'OPEN'},
    {id: 't-rt-09', from: 'rtanj-sedlo-zapad',      to: 'rtanj-baba',             difficulty: 3, status: 'OPEN'},
    {id: 't-rt-10', from: 'rtanj-baba',             to: 'rtanj-siljak',           difficulty: 4, status: 'OPEN'},
    {id: 't-rt-11', from: 'rtanj-siljak',           to: 'rtanj-sever-raskrsnica', difficulty: 4, status: 'OPEN'},
    {id: 't-rt-12', from: 'rtanj-sever-raskrsnica', to: 'rtanj-tomica-koliba',    difficulty: 3, status: 'OPEN'},
    {id: 't-rt-13', from: 'rtanj-sever-raskrsnica', to: 'rtanj-vidikovac-sever',  difficulty: 2, status: 'OPEN'},
    {id: 't-ta-01', from: 'tara-dom-mitrovac',   to: 'tara-raskrsnica-01',  difficulty: 1, status: 'OPEN'},
    {id: 't-ta-02', from: 'tara-dom-mitrovac',   to: 'tara-izvor-ladjevac', difficulty: 1, status: 'OPEN'},
    {id: 't-ta-03', from: 'tara-izvor-ladjevac', to: 'tara-sedlo-tepih',    difficulty: 1, status: 'OPEN'},
    {id: 't-ta-04', from: 'tara-raskrsnica-01',  to: 'tara-sedlo-tepih',    difficulty: 1, status: 'OPEN'},
    {id: 't-ta-05', from: 'tara-sedlo-tepih',    to: 'tara-raskrsnica-02',  difficulty: 2, status: 'OPEN'},
    {id: 't-ta-06', from: 'tara-raskrsnica-02',  to: 'tara-banjska-stena',  difficulty: 2, status: 'OPEN'},
    {id: 't-ta-07', from: 'tara-raskrsnica-02',  to: 'tara-kozji-rid',      difficulty: 4, status: 'OPEN'},
    {id: 't-ta-08', from: 'tara-raskrsnica-01',  to: 'tara-kozji-rid',      difficulty: 3, status: 'OPEN'},
    {id: 't-ta-09', from: 'tara-kozji-rid',      to: 'tara-raskrsnica-03',  difficulty: 3, status: 'OPEN'},
    {id: 't-ta-10', from: 'tara-dom-mitrovac',   to: 'tara-raskrsnica-03',  difficulty: 2, status: 'OPEN'},
    {id: 't-ta-11', from: 'tara-raskrsnica-03',  to: 'tara-zboriste',       difficulty: 3, status: 'OPEN'},
    {id: 't-ta-12', from: 'tara-zboriste',       to: 'tara-izvor-mita',     difficulty: 2, status: 'OPEN'},
    {id: 't-ta-13', from: 'tara-izvor-mita',     to: 'tara-dom-mitrovac',   difficulty: 2, status: 'OPEN'}
  ] AS row
  MATCH (a:Point {id: row.from}), (b:Point {id: row.to})
  WITH a, b, row, round(point.distance(a.location, b.location) / 1000.0, 2) AS dist
  MERGE (a)-[t:TRAIL]->(b)
  SET t.id = row.id,
      t.distance = dist,
      t.durationMin = toInteger(round(dist * 15.0 + abs(a.elevation - b.elevation) / 10.0)),
      t.difficulty = row.difficulty,
      t.status = row.status
}

// ============================================================
// 5. OBJAVLJENE KORISNIČKE RUTE
// ============================================================
CALL {
  UNWIND [
    {
      id: 'route-midzor-klasik',
      authorId: 'u1',
      name: 'Uspon na Midžor preko izvora',
      description: 'Lakša južna trasa od doma Babin zub do najvišeg vrha Stare planine, sa dva izvora pijaće vode usput.',
      createdAt: '2026-12-18T09:30:00Z',
      pointIds: ['dom-babin-zub', 'sp-raskrsnica-01', 'sp-raskrsnica-02', 'sp-izvor-studenac', 'sp-sedlo-tupanar', 'sp-tupanar', 'sp-izvor-midzor', 'midzor'],
      waypointIds: ['dom-babin-zub', 'sp-izvor-midzor', 'midzor']
    },
    {
      id: 'route-babin-zub-krug',
      authorId: 'u2',
      name: 'Kružna tura oko Babinog zuba',
      description: 'Poludnevna kružna šetnja preko vrha Babin zub, sedla Ploče i izvora Studenac.',
      createdAt: '2026-12-19T11:15:00Z',
      pointIds: ['dom-babin-zub', 'babin-zub', 'sp-sedlo-ploce', 'sp-izvor-studenac', 'sp-raskrsnica-02', 'sp-raskrsnica-01', 'dom-babin-zub'],
      waypointIds: ['dom-babin-zub', 'babin-zub', 'sp-izvor-studenac']
    },
    {
      id: 'route-rtanj-siljak',
      authorId: 'u3',
      name: 'Južni uspon na Šiljak',
      description: 'Klasična južna staza na vrh Rtnja sa dopunom vode na izvoru Golaš.',
      createdAt: '2026-12-20T08:00:00Z',
      pointIds: ['rtanj-dom', 'rtanj-raskrsnica-jug', 'rtanj-izvor-golas', 'rtanj-sedlo-jug', 'rtanj-siljak'],
      waypointIds: ['rtanj-dom', 'rtanj-izvor-golas', 'rtanj-siljak']
    },
    {
      id: 'route-tara-banjska',
      authorId: 'u1',
      name: 'Mitrovac – Banjska stena',
      description: 'Lagana šumska šetnja pored izvora Lađevac i Tepih livade do najlepšeg vidikovca na Tari.',
      createdAt: '2026-12-21T14:45:00Z',
      pointIds: ['tara-dom-mitrovac', 'tara-izvor-ladjevac', 'tara-sedlo-tepih', 'tara-raskrsnica-02', 'tara-banjska-stena'],
      waypointIds: ['tara-dom-mitrovac', 'tara-banjska-stena']
    }
  ] AS rd
  MATCH (u:User {id: rd.authorId})
  MERGE (r:Route {id: rd.id})
  SET r.name = rd.name,
      r.description = rd.description,
      r.createdAt = datetime(rd.createdAt)
  MERGE (u)-[:CREATED]->(r)
  WITH r, rd
  UNWIND range(0, size(rd.pointIds) - 1) AS idx
  MATCH (p:Point {id: rd.pointIds[idx]})
  MERGE (r)-[v:VIA {seq: idx}]->(p)
  SET v.isWaypoint = (rd.pointIds[idx] IN rd.waypointIds)
  WITH DISTINCT r, rd
  UNWIND range(0, size(rd.pointIds) - 2) AS i
  MATCH (a:Point {id: rd.pointIds[i]})-[t:TRAIL]-(b:Point {id: rd.pointIds[i + 1]})
  WITH r, round(sum(t.distance), 2) AS totalDist,
       toInteger(sum(t.durationMin)) AS totalDur,
       sum(CASE WHEN b.elevation > a.elevation THEN b.elevation - a.elevation ELSE 0 END) AS elevationGain,
       max(t.difficulty) AS maxDifficulty
  SET r.totalDistance = totalDist,
      r.totalDurationMin = totalDur,
      r.elevationGain = elevationGain,
      r.maxDifficulty = maxDifficulty
}

// ============================================================
// 6. POČETNE OCENE RUTA
// ============================================================
CALL {
  UNWIND [
    {userId: 'u2', routeId: 'route-midzor-klasik',  score: 5, comment: 'Odlična staza, izvor pod Midžorom je spas.',   createdAt: '2026-12-20T18:00:00Z'},
    {userId: 'u3', routeId: 'route-midzor-klasik',  score: 4, comment: 'Prelep pogled sa vrha, malo vetrovito.',       createdAt: '2026-12-21T12:10:00Z'},
    {userId: 'u1', routeId: 'route-rtanj-siljak',   score: 5, comment: 'Klasičan uspon, dobro markirano.',             createdAt: '2026-12-21T16:30:00Z'},
    {userId: 'u2', routeId: 'route-tara-banjska',   score: 5, comment: 'Idealno za početnike i celodnevni izlet.',     createdAt: '2026-12-22T10:00:00Z'}
  ] AS rt
  MATCH (u:User {id: rt.userId}), (r:Route {id: rt.routeId})
  MERGE (u)-[rel:RATED]->(r)
  SET rel.score = rt.score,
      rel.comment = rt.comment,
      rel.createdAt = datetime(rt.createdAt)
}

SET seed.applied = true;

// Dopuni samo nedostajuće podatke u bazama napravljenim starom skriptom.
MATCH (:User)-[rel:RATED]->(:Route)
WHERE rel.stars IS NOT NULL
SET rel.score = coalesce(rel.score, rel.rating, rel.stars)
REMOVE rel.stars;

MATCH (r:Route)-[v:VIA]->(a:Point), (r)-[w:VIA]->(b:Point), (a)-[t:TRAIL]-(b)
WHERE w.seq = v.seq + 1 AND (r.elevationGain IS NULL OR r.maxDifficulty IS NULL)
WITH r, sum(CASE WHEN b.elevation > a.elevation THEN b.elevation - a.elevation ELSE 0 END) AS gain,
     max(t.difficulty) AS difficulty
SET r.elevationGain = coalesce(r.elevationGain, gain),
    r.maxDifficulty = coalesce(r.maxDifficulty, difficulty);

// Ranija demo vrednost nije bila korišćena za prijavu.
MATCH (u:User) WHERE u.id IN ['u1', 'u2', 'u3'] AND u.password = '123'
REMOVE u.password;
