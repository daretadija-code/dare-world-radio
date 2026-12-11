# Dare World Radio 3.7.0 — Plan razvoja, revizija centralnog kataloga i evidencija izmena

**Datum:** 2026-12-11  
**Verzija:** 3.7.0 (Windows + Android, ndroidVersionCode = 30700)  
**Prethodna verzija:** 3.6.0 (ostaje potpuno zasebna)  
**Administrator:** Darko Tadić (dare.tadija@gmail.com)  

## 1. Rezime revizije centralnog kataloga

- **Broj stanica pre revizije (3.6.0):** 63247
- **Broj stanica posle revizije (3.7.0):** 63088
- **Broj država:** 234 | **Broj gradova:** 3746
- **Uklonjeni potvrđeni duplikati:** 159
- **Ispravljene / obogaćene stanice:** 43
- **Zajednički SHA-256 (catalog.db.gz / catalog.db.bin):** `4eab363de843e869a59e10ecf180d8eafb4a5ba5256a84bfeb0fcf1e565f3f42`
- **SQLite SHA-256 (catalog.db):** `1dc5309ef35ec01b6f902beb2511cc9d01059918eb6781396774fcf6f8f4eae3`

## 2. Forenzička provera OK Radija (Srbija)

Uživo proverom HTTP/ICY zaglavlja i trenutnog StreamTitle u realnom vremenu potvrđeno je:
1. **Zadržan i ispravljen kanonski zapis:** OK Radio (c97e2821-9f9e-4ee3-b043-25823e459832, Beograd, https://sslstream.okradio.net/;, AAC+ 128 kbps, 10.915 glasova) — UUID je očuvan tako da postojeće omiljene stanice korisnika ostaju netaknute.
2. **Uklonjen potvrđen duplikat #1:** Ok Radio (dwr-v27-66890d772931dcb4, https://stream.okradio.net:8054/;, icy-name: OKRADIO-Beograd8054) — emitovao identičnu pesmu u istom trenutku (Miroslav Ilic - Probudi se srce moje) kao glavni strim.
3. **Uklonjen potvrđen duplikat #2:** Ok Radio - Radio Ok - Ok Radio (dwr-v27-79a4703660119b9f, https://stream1.okradio.net/;, icy-name: OK Radio 94.2FM) — agregatorski duplikat istog programa.
4. **Uklonjen potvrđen duplikat OK Radio Boem:** Radio Ok Boem (dwr-v27-99e30f3d84671d61, https://stream.okplus.rs/listen/boem/;*.mp3) — identičan server/mount i StreamTitle kao kanonski OK Radio Boem (4f9ba177-c271-434f-92e1-954f345aca20, Beograd).
5. **Sačuvane posebne stanice iste grupacije:** OK Radio Prelo (88d6361f-c3f7-45bd-a8ae-b7d0e90a9733) i OK radio plus (dd72176-a374-4119-ad34-f1fda65bbc1f).

## 3. Izveštaj o obradi dostavljenog paketa stanica: Makedonija (34 fajla)

Svih 34 .pls/.m3u fajlova je učitano, upoređeno sa centralnim katalogom i testirano uživo:
- **12 aktivnih strimova:** svi već postoje u centralnom katalogu; iskorišćeni su za dopunu gradova (Skopje, Bitola, Kičevo, Štip) i uklanjanje duplikata (*Radio Fortuna 96.8 FM*, *Radio 105 Bombarder*, *Lider FM 107,4*, *Sky Radio 102.5 FM*, *Kanal 77*).
- **1 ugašeni Radionomy preusmereni strim (Kratovo Radio.pls):** preusmerava na nepovezani RTFM Lounge (Azerion) — nije dodat u katalog.
- **21 nedostupan/ugašen strim (NXDOMAIN, HTTP 404, HTTP 403 bez tokena ili timeout):** nije dodat u javni katalog u skladu sa pravilom da se neprovereni ili neispravni zapisi ne dodaju.

| Fajl | URL iz fajla | Status uživo | Ishod u katalogu |
|---|---|---|---|
| 105 bombarder radio Bitola.pls | `http://radio105.makbots.com:21010/` | AKTIVAN (MP3 128 kbps sa /;) | Već u katalogu — obogaćen grad / očišćeni duplikati |
| 106 Radio Bitola.pls | `http://ss1.mk.checast.com:21100/live` | NEDOSTUPAN (No such host is known. (ss1.mk.checast.com:21100)) | Nije dodato (neispravan/ugašen strim) |
| 5 FM Radio Veles.pls | `http://176.9.59.144:8038/5fmveles` | NEDOSTUPAN (The operation was canceled.) | Nije dodato (neispravan/ugašen strim) |
| Akord Radio Kičevo.pls | `http://radioakord.dyndns.org:8000/` | AKTIVAN (SHOUTcast v1 ICY 200 OK) | Već u katalogu — obogaćen grad / očišćeni duplikati |
| Aleksandar Makedonski Radio Kičevo.pls | `http://ss1.mk.checast.com:21294/48.aac` | NEDOSTUPAN (No such host is known. (ss1.mk.checast.com:21294)) | Nije dodato (neispravan/ugašen strim) |
| Biser Radio Makedonija.pls | `https://eu4.fastcast4u.com/proxy/stilradiomk?mp=/stream/2` | NEDOSTUPAN (Non-audio HTTP 404 (text/html)) | Nije dodato (neispravan/ugašen strim) |
| Bravo Radio Kumanovo.pls | `http://80.77.157.10:8000/` | NEDOSTUPAN (The operation was canceled.) | Nije dodato (neispravan/ugašen strim) |
| Capitol FM Radio Skoplje.pls | `http://89.205.127.244:8000/` | NEDOSTUPAN (The operation was canceled.) | Nije dodato (neispravan/ugašen strim) |
| City Radio Skoplje.pls | `http://176.9.117.123:9998/` | AKTIVAN (MP3 128 kbps sa /;) | Već u katalogu — obogaćen grad / očišćeni duplikati |
| Folk Radio Skoplje.pls | `http://89.205.127.244:8002/` | NEDOSTUPAN (The operation was canceled.) | Nije dodato (neispravan/ugašen strim) |
| Fortuna Radio Skoplje.pls | `http://radiofortuna.ipradio.mk:10000/;` | AKTIVAN (HTTP 200) | Već u katalogu — obogaćen grad / očišćeni duplikati |
| Gradski Radio Media service Skoplje.m3u | `https://dc1.serverse.com/proxy/akrpnnld/stream.m3u` | AKTIVAN (HTTP 200) | Već u katalogu — obogaćen grad / očišćeni duplikati |
| Hit Radio Skoplje.pls | `http://radio.shoutcast.mk:8062/stream` | NEDOSTUPAN (The operation was canceled.) | Nije dodato (neispravan/ugašen strim) |
| Joker Radio Komanovo.pls | `https://cast.hostingstreams-sladi.com/proxy/dacko1?mp=/stream` | NEDOSTUPAN (The operation was canceled.) | Nije dodato (neispravan/ugašen strim) |
| Kavadarci Radio.pls | `http://176.9.59.144:8096/stream` | NEDOSTUPAN (The operation was canceled.) | Nije dodato (neispravan/ugašen strim) |
| Kometa Radio Gostivar.pls | `http://ss1.mk.checast.com:21070/48.aac` | NEDOSTUPAN (No such host is known. (ss1.mk.checast.com:21070)) | Nije dodato (neispravan/ugašen strim) |
| Kratovo Radio.pls | `http://streaming.radionomy.com/RadioKratovo` | Preusmereno na nepovezan RTFM Lounge (Radionomy ugašen) | Preskočeno (nije Kratovo Radio) |
| Lider Radio Skoplje.pls | `http://liderfm.ipradio.mk:10002/;` | AKTIVAN (HTTP 200) | Već u katalogu — obogaćen grad / očišćeni duplikati |
| Makedonsko radio 1.pls | `https://vod-c57.interspace.com:443/channel_abr/47/playlist.m3u8` | AKTIVAN (HTTP 200) | Već u katalogu — obogaćen grad / očišćeni duplikati |
| Makedonsko radio 2.pls | `https://vod-c57.interspace.com:443/channel_abr/48/playlist.m3u8` | AKTIVAN (HTTP 200) | Već u katalogu — obogaćen grad / očišćeni duplikati |
| Makedonsko radio 3.pls | `https://vod-c57.interspace.com:443/channel_abr/49/playlist.m3u8` | AKTIVAN (HTTP 200) | Već u katalogu — obogaćen grad / očišćeni duplikati |
| Makedonsko radio sat.pls | `https://vod-c57.interspace.com:443/channel_abr/50/playlist.m3u8` | NEDOSTUPAN (Non-audio HTTP 403 (text/html)) | Nije dodato (neispravan/ugašen strim) |
| Mreža Kanal 77 Radio Štip.m3u | `https://radiocnd.mms.mk/proxy/reactradio/stream.m3u` | AKTIVAN (HTTP 200) | Već u katalogu — obogaćen grad / očišćeni duplikati |
| Ohrid 24 Radio.pls | `http://ss1.mk.checast.com:21090/live` | NEDOSTUPAN (No such host is known. (ss1.mk.checast.com:21090)) | Nije dodato (neispravan/ugašen strim) |
| Play FM Radio Struga.pls | `http://radio.shoutcast.mk:8046/stream` | NEDOSTUPAN (The operation was canceled.) | Nije dodato (neispravan/ugašen strim) |
| Sky Radio Skoplje.pls | `http://s1.skyradio.com.mk:8002/;` | AKTIVAN (HTTP 200) | Već u katalogu — obogaćen grad / očišćeni duplikati |
| Sportsko Radio Skoplje.m3u | `https://stream.zemi.mk:8080/1?1631705108790` | AKTIVAN (HTTP 200) | Već u katalogu — obogaćen grad / očišćeni duplikati |
| Star Radio Makedonija.pls | `https://eu4.fastcast4u.com/proxy/radiostarmk?mp=/1` | NEDOSTUPAN (Non-audio HTTP 404 (text/html)) | Nije dodato (neispravan/ugašen strim) |
| Stil Radio Makedonija.pls | `https://eu4.fastcast4u.com/proxy/stilradiomk?mp=` | NEDOSTUPAN (Non-audio HTTP 404 (text/html)) | Nije dodato (neispravan/ugašen strim) |
| stop Radio HIT Macedonia.pls | `http://88.85.99.43:8000/hitportal` | NEDOSTUPAN (Non-audio HTTP 404 (text/html)) | Nije dodato (neispravan/ugašen strim) |
| TIM Radio Bitola.pls | `http://freeuk1.listen2myradio.com:13867/` | NEDOSTUPAN (The operation was canceled.) | Nije dodato (neispravan/ugašen strim) |
| TLIG Radio Macedonia.pls | `http://46.28.49.164:7732/stream` | NEDOSTUPAN (The operation was canceled.) | Nije dodato (neispravan/ugašen strim) |
| Vink Radio Skopje.pls | `http://eu4.fastcast4u.com:5724/stream/4/` | NEDOSTUPAN (No connection could be made because the target machine actively refused it. (eu4.fastcast4u.com:5724)) | Nije dodato (neispravan/ugašen strim) |
| Zona M Radio Skoplje.pls | `http://89.205.97.121:8000/;` | NEDOSTUPAN (The operation was canceled.) | Nije dodato (neispravan/ugašen strim) |

## 4. Spisak ispravljenih i obogaćenih stanica (43)

| Država | Stanica | Grad | UUID | Razlog izmene |
|---|---|---|---|---|
| BA | Das Extra Radio Bijeljina | Bijeljina | `37c40862-550e-4476-9b2b-e0fdbedd0a0a` | Obogaćeni podaci iz uklonjenog duplikata (Das Extra Radio Bijeljina) |
| BA | Kontakt Radio | Banja Luka | `c0105a63-b8ae-475b-a153-a0406e139ef8` | Obogaćeni podaci iz uklonjenog duplikata (Kontakt Radio) |
| BA | Narodni radio Zenica | Zenica | `dwr-v27-8aa751b25ecf4cf2` | Obogaćeni podaci iz uklonjenog duplikata (Narodni Radio Zenica) |
| BA | Radio Brcko | Brčko | `6b44469f-51c3-4625-ab55-d900de40da86` | Obogaćeni podaci iz uklonjenog duplikata (Radio Brcko) |
| BA | Radio Kalesijski Ba | Kalesija | `dwr-v27-e16d4647a2249d42` | Obogaćeni podaci iz uklonjenog duplikata (Radio Kalesijski Ba) |
| BA | Radio Stjepkovica - Brčko | Brčko | `dwr-v27-ce729a2090362df0` | Obogaćeni podaci iz uklonjenog duplikata (Radio Stjepkovica - Brčko) |
| DE | Radio HBR | Nordrhein-Westfalen | `9617eed7-0601-11e8-ae97-52543be04c81` | Obogaćeni podaci iz uklonjenog duplikata (RadioHBR) |
| HR | Enter Zagreb | Grad Zagreb | `dwr-v27-fc27b3b646b05b2a` | Obogaćeni podaci iz uklonjenog duplikata (ENTER Zagreb) |
| HR | Folk Radio Kneginec | Kneginec | `94ec1212-bbd5-45fe-ae26-3f107c5c18c0` | Obogaćeni podaci iz uklonjenog duplikata (Folk Radio Kneginec) |
| HR | Otvoreni LIVE | Zagreb | `c889187f-310f-4e2b-898b-6cb79122e200` | Obogaćeni podaci iz uklonjenog duplikata (Otvoreni Radio) |
| HR | Radio Maestral | Pula | `dwr-v27-06e43a657d266e28` | Obogaćeni podaci iz uklonjenog duplikata (Radio Maestral) |
| HR | Radio Slunj | Trg dr. Franje Tuđmana 14 | `dwr-v27-dc0c0cf485c48674` | Obogaćeni podaci iz uklonjenog duplikata (Radio Slunj) |
| ME | Bum Radio Podgorica | Podgorica | `dwr-v27-572a6d6b390d3855` | Obogaćeni podaci iz uklonjenog duplikata (Bum Radio Podgorica) |
| MK | City Radio | Skopje | `dwr-v27-271d93fb2497c461` | Dodat grad Skopje (potvrđeno uživo iz Makedonija paketa) |
| MK | Gradski Media Servis | Skopje | `dwr-v27-e40e6f83aec08cb1` | Dodat grad Skopje (potvrđeno uživo iz Makedonija paketa) |
| MK | Lider FM 107,4 | Skopje | `884b8ccd-d770-4f9a-a504-126c99829b47` | Dodat grad Skopje (potvrđeno iz Makedonija paketa) |
| MK | Radio 105 Bombarder | Bitola | `5361807e-7732-42b9-8788-2bb33f57819a` | Dodat grad Bitola (potvrđeno iz Makedonija paketa) |
| MK | Radio Akord | Kičevo | `dwr-v27-ad5e75f209779fdc` | Dodat grad Kičevo (potvrđeno uživo ICY 200 OK iz Makedonija paketa) |
| MK | Radio Fortuna 96.8 FM | Skopje | `e9587234-cad2-4953-8d0c-73d95abcd09b` | Dodat grad Skopje (potvrđeno iz Makedonija paketa) |
| MK | Radio Meff | Prilep | `0bab9059-8fb9-4590-96fe-efebaf99753c` | Obogaćeni podaci iz uklonjenog duplikata (Radio MEFF) |
| MK | Sky Radio 102.5 Skopje, Macedonia | Skopje | `e707cfc1-6d40-45ab-95dd-8b780de207b8` | Dodat grad Skopje (potvrđeno iz Makedonija paketa) |
| MK | Канал 77 Радио Мрежа | Štip | `f622086a-f54e-41d3-b135-9c7d38ab56d6` | Dodat grad Štip (potvrđeno iz Makedonija paketa) |
| RS | Naxi Ex-Yu Rock | Beograd | `src-d4ac797f032763f9106eb3be` | Obogaćeni podaci iz uklonjenog duplikata (Naxi EX-YU Rock Radio) |
| RS | OK Radio | Beograd | `c97e2821-9f9e-4ee3-b043-25823e459832` | Standardizovan naziv (OK Radio), dodat grad Beograd i očišćen nocache parametar strima |
| RS | Radio 34 | Kragujevac | `dwr-v27-4afd73a586698352` | Obogaćeni podaci iz uklonjenog duplikata (Radio 34) |
| RS | Radio Antena Bor | Bor | `dwr-v27-05e7c50d541b1111` | Obogaćeni podaci iz uklonjenog duplikata (Radio Antena Bor) |
| RS | Radio Levač | Rekovac | `dwr-v27-92923fbf4d2a565f` | Obogaćeni podaci iz uklonjenog duplikata (Radio Levač) |
| RS | Radio Pancevo | Pančevo | `dwr-v27-52b95a1dc35182e2` | Obogaćeni podaci iz uklonjenog duplikata (Radio Pančevo) |
| RS | Radio S1 | Beograd | `ee16d62a-c4ba-4bb0-be5b-2ddaa571a0ba` | Obogaćeni podaci iz uklonjenog duplikata (Radio S1) |
| RS | Radio S3 | Beograd | `bfbe02c2-eadc-4d37-9f69-f57104aad8aa` | Obogaćeni podaci iz uklonjenog duplikata (Radio S3) |
| RS | Radio S3 Južni | Beograd | `4e2dee09-d692-42b7-aff6-7caced5b14d3` | Obogaćeni podaci iz uklonjenog duplikata (Radio S3 Juzni) |
| RS | Radio Sljivovica | Kraljevo | `6b308c2a-523a-4453-9e89-2e8d4c441652` | Obogaćeni podaci iz uklonjenog duplikata (Radio Sljivovica) |
| RS | Radio Šumadinac | Aranđelovac | `acf5ee7c-2d17-4714-8a0b-1db39a9343b4` | Obogaćeni podaci iz uklonjenog duplikata (Radio Šumadinac) |
| RS | Resavski radio | Veliki Popović | `bfcfd328-fe96-4f4f-9044-623ba6341078` | Obogaćeni podaci iz uklonjenog duplikata (Resavski Radio) |
| RS | Romski Radio Nena | Obrenovac | `dwr-v27-7e7c873d187e10aa` | Obogaćeni podaci iz uklonjenog duplikata (Romski Radio Nena) |
| RS | Rubin Plus Radio | Kruševac | `src-4e51e3fa12dbfa4461e1675d` | Obogaćeni podaci iz uklonjenog duplikata (Rubin Plus Radio) |
| RU | Милицейская волна НН |  | `d6ed3e95-0943-4fd7-9281-cae9caf5362c` | Obogaćeni podaci iz uklonjenog duplikata (Милицейская Волна Москва 107.8 FM) |
| SI | Hitradio Center | Ljubljana | `d8ed96be-3c9f-11ea-8dd7-52543be04c81` | Obogaćeni podaci iz uklonjenog duplikata (Hitradio Center) |
| SI | Radio Facebook | Mengeš | `dwr-v27-f307670fe590ca84` | Obogaćeni podaci iz uklonjenog duplikata (Radio Facebook) |
| SI | Radio Rogla | Slovenske Konjice | `6ef88e96-e75b-4392-b95b-0cda1e4f0c83` | Obogaćeni podaci iz uklonjenog duplikata (Radio Rogla) |
| SI | Radio Salomon | Ljubljana | `899754f4-2014-11e9-a80b-52543be04c81` | Obogaćeni podaci iz uklonjenog duplikata (Radio Salomon) |
| US | Fine Arts Radio high rat | New York | `fdf66a52-4265-4c56-a673-5137eeed7e78` | Obogaćeni podaci iz uklonjenog duplikata (WMNR Fine Arts Radio) |
| VN | KALI SAIGON | Santa Ana CA | `e60fbd20-6903-45a8-bb9c-de5e704c3bb4` | Obogaćeni podaci iz uklonjenog duplikata (Saigon Radio 106.3 FM) |

## 5. Evidencija uklonjenih potvrđenih duplikata (159)

| Država | Uklonjena stanica | Uklonjen UUID | Zadržana kanonska stanica | Razlog |
|---|---|---|---|---|
|  | Mantra FM | `fd739ac7-57a0-11e8-b0ce-52543be04c81` | Mantra FM (`0f5988d8-2a91-4883-8adb-aeb3f2e6212d`) | Identičan normalizovan URL strima (streamlky.alsolnet.com/mantrafm) |
| AR | FM Cielo | `62e8c48e-5611-4a61-8ae9-33dce0edcf56` | Radio Cielo - FM 106.9 mhz (Zarate) (`157ba596-f7ac-429a-b435-863566700ae0`) | Identičan normalizovan URL strima (streamall.alsolnet.com/radiocielo) |
| AR | FMQ | `92709976-d90b-4fc0-8628-8f5df3736bcc` | FMQ (`b2804605-c482-4c92-ae2e-968eaf689e56`) | Identičan normalizovan URL strima (streamlky.alsolnet.com/radiofmq) |
| AR | Radio Express Posadas 88.1 FM | `de9573e0-4a4a-44b8-b39f-339e1b75d639` | Cadena Express 88.1 FM (`a8856cb0-5803-49be-ba24-e2e6e77e6687`) | Identičan normalizovan URL strima (streamall.alsolnet.com/cadenaexpress) |
| AU | Caama Radio | `ce1ce1b9-bc83-4712-beda-f1fcf0e9aa0b` | 8KIN CAAMA Radio (`30ae0649-b3f0-4c3e-9b8a-ae55d0fe7696`) | Identičan normalizovan URL strima (streamer.radio.co/sa67d9a81d/listen) |
| BA | Avaz | `dwr-v27-55e982e164690930` | avaz radio (`7b1b984d-4ee2-42cb-b7ad-143d8837bea4`) | Identičan normalizovan URL strima (51.254.61.148:8222) |
| BA | Balkan Hip-Hop Radio | `dwr-v27-5c7dc7d84d7a441e` | Balkan Hip-Hop Radio (`ce2b6ae2-7650-461a-8324-a36a39631bd7`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Balkan Hip-Hop radio') |
| BA | Bihac | `dwr-v27-634f3c8ae48be390` | Bihac (`ac933246-63e5-4e80-bd6e-b6f03f5cf07e`) | Identičan normalizovan URL strima (hydra.shoutca.st:8249/stream) |
| BA | Das Extra Radio Bijeljina | `dwr-v27-c9bfd2d70d26d6f3` | Das Extra Radio Bijeljina (`37c40862-550e-4476-9b2b-e0fdbedd0a0a`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'dasextra') |
| BA | eXtra radio | `dwr-v27-cb5d35c9e9edd8eb` | eXtra Radio (`dwr-v27-26b22fbae12725cf`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'eXtra radio - 103 FM') |
| BA | HIT FM Radio Sarajevo | `dwr-v27-f3ade11d1ffac638` | Hit FM Radio Sarajevo (`dwr-ba-hitfm-sarajevo`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Hit FM') |
| BA | Kontakt Radio | `dwr-v27-acf764863c4154fb` | Kontakt Radio (`c0105a63-b8ae-475b-a153-a0406e139ef8`) | Neispravan/HTML duplikat aktivne stanice (Non-audio HTTP 200 (text/html)) |
| BA | Krajiški Radio Dubica | `ad01d96d-134b-4b24-879c-affdaef84042` | Krajiški Radio Dubica (`dwr-v27-f58c0197593a16d6`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Krajiski Stream') |
| BA | Narodni Radio Zenica | `a3774158-97cf-4627-953b-06cd334028fd` | Narodni radio Zenica (`dwr-v27-8aa751b25ecf4cf2`) | Neispravan/HTML duplikat aktivne stanice (Non-audio HTTP 200 (text/html)) |
| BA | Novi | `576f699f-d469-48dc-b085-55c5b1e6aa21` | Novi (`dwr-v27-fa980ad054454f43`) | Identičan normalizovan URL strima (cast2.name.ba:8119/stream) |
| BA | Radio Bobovac | `d258ac1d-6dff-4915-a14c-a0b78309cbe4` | Radio Bobovac (`dwr-v27-896ab67474afce0d`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Hrvatski radio Bobovac') |
| BA | Radio Brcko | `dwr-v27-8273b9c98fc3c354` | Radio Brcko (`6b44469f-51c3-4625-ab55-d900de40da86`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Brcko (Tel: + 387 49 215 435)') |
| BA | Radio Čaršija | `f6334c2f-56c3-440b-af33-c882c77e0b95` | Radio Čaršija (`dwr-v27-316d0c5acaf78a45`) | Neispravan/HTML duplikat aktivne stanice (Non-audio HTTP 200 (text/html)) |
| BA | Radio Kakanj | `dwr-v27-dccdfe7300996eea` | Kakanj, Radio Kakanj (`1b52f3a0-2920-4f17-a549-73c85713385f`) | Identičan normalizovan URL strima (cast2.name.ba:8067) |
| BA | Radio Kalesijski Ba | `dwr-v27-3f7236c530e86ee8` | Radio Kalesijski Ba (`dwr-v27-e16d4647a2249d42`) | Identičan normalizovan URL strima (stream1.srvnetplus.com:18102) |
| BA | Radio Kameleon | `dwr-v27-ea29d5a9c39abc7c` | Radio Kameleon Tuzla (`33f25513-5120-4a20-9f1c-dbaa26e0b9cc`) | Identičan normalizovan URL strima (radiokameleon.radioca.st) |
| BA | Radio M plus | `42dad1c8-cbd2-4fea-85da-451f8da17bfd` | Radio M Plus (`dwr-v27-1e956f48069b4099`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'RADIO M PLUS') |
| BA | Radio Maria | `755b5dba-a80d-4fc2-9458-1ea6302c2626` | Radio Maria (`dwr-v27-9c03b83040bc5beb`) | Identičan normalizovan URL strima (dreamsiteradiocp2.com:8076) |
| BA | Radio Sehara | `dwr-v27-50f363edcc239ee0` | Radio Sehara (`8e1890ff-a74c-484c-b3df-aa5346c03c61`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'AlienWare') |
| BA | Radio Stjepkovica - Brčko | `7e851dc2-d382-48e4-b048-80bd123fc5f2` | Radio Stjepkovica - Brčko (`dwr-v27-ce729a2090362df0`) | Neispravan/HTML duplikat aktivne stanice (Non-audio HTTP 200 (text/html)) |
| BA | Radio TNT Travnik | `dwr-v27-6c9e7beb5956b6ba` | Radio TNT Travnik (`7f1674bf-460e-4a73-ab82-6064a591ecb0`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'TNT Travnik') |
| BA | RTV Doboj | `b230efa9-6ef3-497d-81ca-0815427d23ff` | RTV Doboj (`dwr-v27-4eda5a782170858b`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Doboj') |
| BA | Skala | `dwr-v27-7f391271ccd731c0` | Skala Radio (`4aa287d0-a765-431a-87ee-e5247a0702f3`) | Identičan normalizovan URL strima (cast2.name.ba:9049) |
| BA | Široki Brijeg | `431024ae-1f64-4478-b43d-82da7466f371` | Široki Brijeg (`dwr-v27-96aca97c9b411a9a`) | Identičan normalizovan URL strima (eu6.fastcast4u.com:5036) |
| BR | Radio Retro | `99f3a96c-495b-4dc7-bc01-f01259875977` | Radio Retrô Brasil (`484d3f26-659c-4e23-be90-f976849a0e89`) | Identičan normalizovan URL strima (s1.reliastream.com/proxy/radioret?mp=/stream:8076) |
| CL | LaRetro | `9741c355-d6c6-4d3f-b3e6-38467a7a7e12` | La Retro 80s Chile (`b669063c-05f3-4386-91f4-cb9ffc722be9`) | Identičan normalizovan URL strima (s2.radio.co/s9ecef4f68/listen) |
| DE | RadioHBR | `060b8844-2837-48f1-b4db-1d7de0ccc6bf` | Radio HBR (`9617eed7-0601-11e8-ae97-52543be04c81`) | Identičan normalizovan URL strima (stream1.radiohbr.de/stream.mp3) |
| GU | 104.3 Boss FM | `02ae07e9-f5e2-4d6b-b86c-dd54f02f1e57` | KIJI 104.3 FM Hagatna, Guam (`6e6df096-631c-4975-b2e0-9331e237b905`) | Identičan normalizovan URL strima (ice10.securenetsystems.net/kiji) |
| HR | Club Music Radio - ExYU-POP-ROCK | `dwr-v27-75d1ed1fc239fe8f` | :: CLUB MUSIC RADIO ::....:: ExYU POP-ROCK ::.. (`c2b49b9a-fb86-4848-9099-da0ba934b3de`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Club Music Radio - ExYU POP-ROCK') |
| HR | Club Music Radio - Folk | `dwr-v27-7776080733bbff50` | :: CLUB MUSIC RADIO ::....:: Folk ::.. (`cce535eb-a691-43a2-8e0f-094b6dad73b8`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Club Music Radio - FOLK') |
| HR | CRASH | `2886bb17-aa5f-41c2-8a4c-063a9d76fca8` | Radio Crash (`dwr-v27-407409e3769ab4a7`) | Identičan normalizovan URL strima (live.radiocrash.net) |
| HR | ENTER Zagreb | `961bc258-0601-11e8-ae97-52543be04c81` | Enter Zagreb (`dwr-v27-fc27b3b646b05b2a`) | Identičan normalizovan URL strima (live.enterzagreb.hr:8023) |
| HR | Folk Radio Kneginec | `dwr-v27-2bb7ea95c1512d14` | Folk Radio Kneginec (`94ec1212-bbd5-45fe-ae26-3f107c5c18c0`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Folk Radio Kneginec') |
| HR | HRT - HR1 | `7e02bc85-f76e-407c-9530-b9341fd2e061` | HRT HR1 (`dwr-v27-3f1b3ef837c980a8`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'PROGRAM1') |
| HR | HRT - HR2 | `dwr-v27-dc0b3eb7ab851cb4` | HRT HR2 (`dwr-v27-cee91d7ba428e59c`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'PROGRAM2') |
| HR | HRT - Radio Sljeme | `dwr-v27-10b4b7daf15d22db` | HRT Radio Sljeme (`961e9c8c-0601-11e8-ae97-52543be04c81`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'SLJEME') |
| HR | Hrvatski radio Valpovština | `dwr-v27-fa6a2331b0889f75` | HRVATSKI RADIO VALPOVŠTINA (`e50ad827-fc7b-4230-84f5-46c9298347c0`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'HRV') |
| HR | JR Radio | `dwr-v27-d915d9a3a21876cc` | JR Radio (`01c95dd5-7c23-43d2-be3e-6ae88a49dc26`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'JR RADIO') |
| HR | KLFM | `bb2b4e89-a76b-4c2c-9777-3102cce8d86a` | KLFM (`dwr-v27-b713f50deddf6c05`) | Neispravan/HTML duplikat aktivne stanice (Non-audio HTTP 200 (text/html)) |
| HR | Krugoval 93.1 MHz | `dwr-v27-d31a8668e98d5c24` | Krugoval (`96242d53-0601-11e8-ae97-52543be04c81`) | Identičan normalizovan URL strima (144.76.172.23:7043) |
| HR | Live Radio | `c94b4ceb-7515-4512-84a0-45ed02d9995f` | Live Radio (`dwr-v27-b13b37e438f4df76`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Live Radio_HR') |
| HR | mojRADIO | `a1badf96-46cd-48dc-8cc2-d68429ad9535` | mojRADIO (`dwr-v27-9bee811cef36126a`) | Identičan normalizovan URL strima (live.mojradio.hr:8194) |
| HR | Otvoreni Radio | `dwr-v27-d8950a0ec1d5bea1` | Otvoreni LIVE (`c889187f-310f-4e2b-898b-6cb79122e200`) | Identičan normalizovan URL strima (stream.otvoreni.hr/stream48) |
| HR | Prvi karlovački Live | `dwr-v27-4e79e883908c24bb` | Hrvatski radio Karlovac (`087085f9-49cb-4c69-abd3-3fd670cca1dd`) | Identičan normalizovan URL strima (s8.iqstreaming.com:8002) |
| HR | Radio Banovina | `dwr-v27-9475ec433416e09c` | Radio Banovina (`96058859-0601-11e8-ae97-52543be04c81`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Banovina') |
| HR | Radio Centar - Studio Poreč | `09415945-dad1-45e2-94e1-f20049c9804d` | Radio Centar-studio Poreč (`dwr-v27-28573283cd71c55c`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'AlienWare') |
| HR | Radio Crkvica | `dbaa221a-59ea-4db4-ad39-a76e39fc2fdd` | Radio Crkvica (`dwr-v27-0385768d3c3c7c4f`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Crkvica') |
| HR | Radio Dalmacija | `dwr-v27-8c0ccdd09ff0cfde` | Radio Dalmacija (`6c586779-317f-4f90-807a-4a458f869f86`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Dalmacija') |
| HR | Radio Istra | `dwr-v27-c5d2ecca04039e01` | Radio Istra (`b52af78c-04c5-4587-b3ea-5ede77dce0d5`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Istra') |
| HR | Radio Kaj | `dwr-v27-5a607408ce661a8c` | Radio Kaj (`38b81da5-2a3b-43c0-b444-ee0f7ad1c18d`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Kaj') |
| HR | Radio Koprivnica | `dwr-v27-95d7322edf83e4f7` | RADIO KOPRIVNICA (`c9b4b33a-89ca-4dbd-9022-d43326ff0b09`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Koprivnica') |
| HR | Radio Korcula | `cfdc4f31-ecba-49d0-a2af-1e3a1212b76a` | Radio Korcula (`dwr-v27-20086d1f6269dd73`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Korcula') |
| HR | Radio Maestral | `e2ce80b6-9f2c-4122-9e87-5e0e0e21a950` | Radio Maestral (`dwr-v27-06e43a657d266e28`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Maestral Pula') |
| HR | Radio Max | `dwr-v27-016488053eef1a35` | Radio Max (`e5a8ffd5-58c7-453a-b286-1197a6b317ad`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'RadioMax') |
| HR | Radio Posavina | `dwr-v27-8dda88c1ce2f804a` | Radio Posavina (`dwr-v27-382f3fc1963c98fc`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Posavina Hr') |
| HR | Radio Slavonija | `dwr-v27-d115056e29c32b91` | Radio Slavonija (`08edf6a5-e15a-11e8-a9cc-52543be04c81`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'none') |
| HR | Radio Slunj | `ad0e86a3-bc0b-4edb-b836-131840f99c5e` | Radio Slunj (`dwr-v27-dc0c0cf485c48674`) | Neispravan/HTML duplikat aktivne stanice (Non-audio HTTP 200 (text/html)) |
| HR | Radio Sunce | `dwr-v27-30407499fdb197be` | Radio Sunce (`963f2771-0601-11e8-ae97-52543be04c81`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'RADIO SUNCE') |
| HR | Ultra Split | `dwr-v27-d2c672b9eb81554a` | Ultra Split (`c3c19c7c-1377-4045-91b5-13c6fc3fc5c7`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Unnamed Server') |
| ME | Bum Radio Podgorica | `5b4d22b0-cef0-465e-981d-f76d11021cd4` | Bum Radio Podgorica (`dwr-v27-572a6d6b390d3855`) | Identičan normalizovan URL strima (r.name.ba:7324) |
| ME | DRS | `dwr-v27-dd36eb972ecf351b` | DRS (`60175170-681f-4fea-9439-af12cbe15d00`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'DRS - Drugacija Radio Stanica') |
| ME | Radio Bar | `dwr-v27-13f303382d0e6d1e` | Radio Bar (`dwr-me-radio-bar`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Bar - Crna Gora') |
| ME | Radio Dux | `dwr-v27-c01ae512b8f1a035` | Radio Dux (`dwr-me-radio-dux`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Dux') |
| ME | Radio Renome | `5cfea3f4-45ad-4ff7-87d3-76978ff1c31b` | Radio Renome (`dwr-v27-db34bbf9a18890b8`) | Identičan normalizovan URL strima (r.name.ba:7316) |
| ME | Radio Renome | `dwr-v27-db34bbf9a18890b8` | Radio Renome (`dwr-v27-dcbe48fa412de6ef`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'RADIORENOME Stream') |
| ME | Radio S3 Crna Gora | `c0d23bdb-6b51-4c82-8eb3-c55690f74209` | Radio S3 Crna Gora (`dwr-v27-7642615dfe774551`) | Identičan normalizovan URL strima (stream.radios.rs:9018) |
| ME | Radio Svetigora | `dwr-v27-97e2bcc291c525e6` | Radio Svetigora (`96088746-0601-11e8-ae97-52543be04c81`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Svetigora') |
| MK | Ekspres Radio | `dwr-v27-98cca934288a872c` | Експрес Радио 101.1 Струмица, Македонија (`7fa6ba8e-839e-49be-b80e-bd0ce9f44e04`) | Identičan normalizovan URL strima (ekspresradio.dyndns.org:8000) |
| MK | Lider FM | `dwr-v27-44606c9a9af9bca9` | Lider FM 107,4 (`884b8ccd-d770-4f9a-a504-126c99829b47`) | Potvrđen duplikat Lider FM 107,4 (identičan URL i ICY) |
| MK | Radio 105 | `dwr-v27-a277229182f0b22f` | Radio 105 Bombarder (`5361807e-7732-42b9-8788-2bb33f57819a`) | Potvrđen duplikat Radio 105 Bombarder (identičan host:21010 i ICY) |
| MK | radio 22 | `9328b039-eae7-4bbd-8bbd-3d17502e73fd` | radio22 (`dwr-v27-93a9018c0d06e718`) | Identičan normalizovan URL strima (radio.server14.kariha.net:8008) |
| MK | Radio Fortuna | `dwr-v27-991f52d6e5802fb3` | Radio Fortuna 96.8 FM (`e9587234-cad2-4953-8d0c-73d95abcd09b`) | Potvrđen duplikat Radio Fortuna 96.8 FM (identičan host i ICY 'Radio Fortuna 96.8 FM') |
| MK | Radio Fortuna 96.8 Skopje, Macedonia | `e8de8dc8-aba2-4d19-9f59-0f1ea7f6b75e` | Radio Fortuna 96.8 FM (`e9587234-cad2-4953-8d0c-73d95abcd09b`) | Potvrđen duplikat Radio Fortuna 96.8 FM sa oštećenim %22 URL-om |
| MK | Radio Kanal 77 Skopje, Macedonia | `cf5dc407-3f39-4608-ba7d-5cb4ce3235d8` | Канал 77 Радио Мрежа (`f622086a-f54e-41d3-b135-9c7d38ab56d6`) | Potvrđen duplikat Kanal 77 (isti radiocnd.mms.mk proxy server) |
| MK | Radio Kavadarci | `dwr-v27-ded54bc4969c1b48` | Radio Kavadarci (`dwr-v27-679710f0409a5aa6`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Kavadarci') |
| MK | Radio MEFF | `dwr-v27-b19010c2ebee13a5` | Radio Meff (`0bab9059-8fb9-4590-96fe-efebaf99753c`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio MEFF Prilep') |
| MK | Sky Radio | `dwr-v27-89f5c1623f60b113` | Sky Radio 102.5 Skopje, Macedonia (`e707cfc1-6d40-45ab-95dd-8b780de207b8`) | Potvrđen duplikat Sky Radio 102.5 FM (identičan server i ICY) |
| MK | Spark Radio | `src-6d7f91903be54925ab7616ae` | Spark Radio (`dwr-v27-55cd92489b5063d4`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Spark Radio MKD') |
| MK | ZONA M1 RADIO | `dwr-v27-0780da9d9b167b73` | Zona M1 Radio (`dwr-v27-10f13542214f260e`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'ZONA M1 RADIO') |
| NO | Radio 3,16 | `8b5143f7-807a-467d-888a-cfa3a6a62d69` | Radio 3,16 - hele Norges kristne radiokanal (`67d1e01a-714e-44c5-8889-8cbd62dd3faa`) | Identičan normalizovan URL strima (streaming.radio.co/se326fb378/listen) |
| RS | Bum Bum Radio | `dwr-v27-ea6948465da17770` | Bum Bum Radio (`8891326d-ec93-4706-85d3-e5230f03607d`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Bum Bum radio') |
| RS | Cool Radio | `d030d9eb-1d16-4185-826a-459871605a6e` | Cool Radio (`dwr-v27-3f1102798af5f54f`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'COOL radio | Serbia') |
| RS | Fan Radio | `dwr-v27-17377e87a198b8dd` | Fan Radio Bajina Bašta (`ee06a4a3-5a6e-45d1-8c15-0905309c587d`) | Identičan normalizovan URL strima (stream.fanradio.info:9000) |
| RS | Krajiški Radio Dubica - Krajiski Radio - Radio Dubica | `dwr-v27-7b811285ae640f82` | Krajiški Radio Dubica (`52d81fb8-07c9-4535-9487-320bdfd240fd`) | Identičan normalizovan URL strima (stream1.srvnetplus.com:18039) |
| RS | LovaLova radio | `dwr-v27-c2e86a1beff65845` | LovaLova radio (`fff863bd-b111-4bed-8bd8-2c06ae70bdaa`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'LovaLova.rs') |
| RS | Naxi EX-YU Rock Radio | `dwr-v27-692406a666ba07d1` | Naxi Ex-Yu Rock (`src-d4ac797f032763f9106eb3be`) | Identičan normalizovan URL strima (naxidigital-exyurock128ssl.streaming.rs:8402) |
| RS | Naxi Radio Apatin | `dwr-v27-d9987b8527c81b4d` | Radio Apatin (`448cbff6-0ab7-11e8-ae97-52543be04c81`) | Identičan normalizovan URL strima (apatin96-naxinacional.streaming.rs:8500) |
| RS | Ok Radio | `dwr-v27-66890d772931dcb4` | OK radio (`c97e2821-9f9e-4ee3-b043-25823e459832`) | Potvrđen duplikat OK Radio Beograd (identičan uživo ICY StreamTitle na portu 8054) |
| RS | Ok Radio - Radio Ok - Ok Radio | `dwr-v27-79a4703660119b9f` | OK radio (`c97e2821-9f9e-4ee3-b043-25823e459832`) | Potvrđen duplikat OK Radio Beograd (identičan uživo ICY 'OK Radio 94.2FM', agregatorski naziv) |
| RS | Podrinje Loznica | `dwr-v27-42f87a5e0befaa43` | Radio Podrinje (`e3451b3c-7492-46e8-b5b3-5211dee58815`) | Identičan normalizovan URL strima (s1.skeletor.rs/podrinje) |
| RS | Radio 34 | `1ab18918-96f9-4d86-ab5e-3f6a027dd628` | Radio 34 (`dwr-v27-4afd73a586698352`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio 34 - Kragujevac') |
| RS | Radio Active | `dwr-v27-d2a45c4a3e904fb4` | Naxi Active Radio (`25c1e82c-7fd6-4153-86c3-b2ba8a4c4f2d`) | Identičan normalizovan URL strima (active96-naxinacional.streaming.rs:8557) |
| RS | Radio Antena Bor | `dwr-txt-rs-antena-bor` | Radio Antena Bor (`dwr-v27-05e7c50d541b1111`) | Neispravan/HTML duplikat aktivne stanice (Non-audio HTTP 200 (text/html)) |
| RS | Radio Bela Crkva | `dwr-v27-4078850dad36607e` | Bela Crkva (`fbc02a04-c600-46d5-b51f-afd851bfbb24`) | Identičan normalizovan URL strima (belacrkva32.streaming.rs:8140) |
| RS | Radio DIR | `dwr-v27-a48d2ca7ff5084d3` | Radio DIR (`95c75fa5-f7fe-45b0-99dd-acb6be4482af`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'RadioDIR') |
| RS | Radio Futog - Futog - Radio Futog 99.5 | `dwr-v27-b6c81017140bf422` | Radio Futog (`9b016d3e-73f7-4dcc-882d-6717d9b2112f`) | Identičan normalizovan URL strima (radio.dukahosting.com:7001) |
| RS | Radio Krupanj | `dwr-v27-01d52417034cd2d4` | Radio Krupanj (`4ac9e68a-8659-4d4f-8386-98792b44d9d0`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Krupanj') |
| RS | Radio Levač | `912bb1ff-5b4d-11ea-be63-52543be04c81` | Radio Levač (`dwr-v27-92923fbf4d2a565f`) | Neispravan/HTML duplikat aktivne stanice (Non-audio HTTP 200 (text/html)) |
| RS | Radio Mackica - Narodna Muzika | `dwr-v27-c4a65f4795967999` | Radio Mackica - Narodna Muzika (`2a491fff-327b-4a67-bcc2-b812de471ed1`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'RADIO MACKICA - NARODNA MUZIKA') |
| RS | Radio Naxi | `f9daee92-36ef-48bb-a18e-c34a03ae46cb` | Radio Naxi (`dwr-v27-076af8624c71f400`) | Identičan normalizovan URL strima (naxi128ssl.streaming.rs:9152) |
| RS | Radio Ok Boem | `dwr-v27-99e30f3d84671d61` | OK Radio Boem (`4f9ba177-c271-434f-92e1-954f345aca20`) | Potvrđen duplikat OK Radio Boem (identičan server/mount i ICY 'OK BOEM Radio') |
| RS | Radio Op Top | `dwr-v27-cc62f80da7781170` | Radio Op Top (`src-c9bce3a56b589f44b0e937f4`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Op- Top Radio Topola') |
| RS | Radio Pančevo | `26a8d0e2-7bf6-41a0-9f6e-63d101cb978b` | Radio Pancevo (`dwr-v27-52b95a1dc35182e2`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Pancevo') |
| RS | Radio Požega | `dwr-v27-1cae6f104b706932` | Radio Požega 94.7 (`cf573473-31d9-4d06-9caa-188a7f8eff10`) | Identičan normalizovan URL strima (radio.dukahosting.com:7033) |
| RS | Radio S1 | `dwr-v27-d89966c180b9ff5c` | Radio S1 (`ee16d62a-c4ba-4bb0-be5b-2ddaa571a0ba`) | Identičan normalizovan URL strima (stream.radios.rs:9000) |
| RS | Radio S3 | `dwr-v27-bb9345f9fe247b6c` | Radio S3 (`bfbe02c2-eadc-4d37-9f69-f57104aad8aa`) | Neispravan/HTML duplikat aktivne stanice (Non-audio HTTP 200 (text/html)) |
| RS | Radio S3 Juzni | `dwr-v27-3a2075bc1b7269df` | Radio S3 Južni (`4e2dee09-d692-42b7-aff6-7caced5b14d3`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio S Juzni') |
| RS | Radio San | `dwr-v27-1a0b33d2c99dd60c` | Radio San (`dwr-v27-c26001f1dbdbd7e4`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio San') |
| RS | Radio Seni | `bdb0d10e-48e8-45d5-9f7b-6d7ea00f6af5` | Radio Seni (`dwr-v27-c2376007ecf8c41a`) | Identičan normalizovan URL strima (server4p.com:7001) |
| RS | Radio Sljivovica | `dwr-v27-9f81e5ec86ea7dc3` | Radio Sljivovica (`6b308c2a-523a-4453-9e89-2e8d4c441652`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Sljivovica Kraljevo') |
| RS | Radio Stara Carsija | `dwr-v27-9e0f5e539aa6b4f3` | Radio Stara Čaršija (`a853adfd-d27f-45be-8fcc-427ce89ae162`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'STARA CARSIJA') |
| RS | Radio Šumadinac | `dwr-v27-5a3712da2f1020a0` | Radio Šumadinac (`acf5ee7c-2d17-4714-8a0b-1db39a9343b4`) | Neispravan/HTML duplikat aktivne stanice (Non-audio HTTP 200 (text/html)) |
| RS | Radio Vidovdan | `dwr-v27-05bbaf4e9019549f` | Radio Vidovdan (`c004e6fa-2ea1-4199-ba96-8092bdd6e760`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Vidovdan') |
| RS | Resavski Radio | `dwr-v27-5a9d213793096ce6` | Resavski radio (`bfcfd328-fe96-4f4f-9044-623ba6341078`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Resavski radio') |
| RS | Rock Radio Beograd - Radio Rock Radio - Rock Radio | `dwr-v27-0534c0b1148fbb55` | Rock Radio Beograd (`db4feb1f-93ad-418d-8124-2896035429d3`) | Identičan normalizovan URL strima (edge9.pink.rs/rockstream) |
| RS | Romski Radio Nena | `dwr-txt-rs-romski-nena` | Romski Radio Nena (`dwr-v27-7e7c873d187e10aa`) | Neispravan/HTML duplikat aktivne stanice (Non-audio HTTP 200 (text/html)) |
| RS | Rubin Plus Radio | `dwr-v27-c2530199700d5fb4` | Rubin Plus Radio (`src-4e51e3fa12dbfa4461e1675d`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'RUBIN PLUS 92.2 fm') |
| RS | Tdi Radio | `dwr-v27-2112ee65612492ab` | TDI Radio (`9618db81-0601-11e8-ae97-52543be04c81`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'TDI Radio') |
| RS | Vajdasagretro | `dwr-v27-2ef5b2027b278d09` | vajdaságretro (`fd3727c6-20bf-4e0c-834c-7d9cf171b571`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Vajdaságretro') |
| RS | VIP Radio | `dwr-v27-fed948b9b8b04044` | Radio VIP (`c7df8c0b-143f-11e8-ae97-52543be04c81`) | Identičan normalizovan URL strima (vip128.streaming.rs:8110) |
| RS | Vladix Radio | `a4231ad2-e576-416c-b7d7-93ebd078d670` | VLADIX radio (`dwr-v27-cd2e3dcc491009ca`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'VLADIX radio') |
| RU | Милицейская Волна Москва 107.8 FM | `6776159c-5fed-488a-a187-6ac90a037e97` | Милицейская волна НН (`d6ed3e95-0943-4fd7-9281-cae9caf5362c`) | Identičan normalizovan URL strima (radiomv.hostingradio.ru/radiomv128.mp3) |
| RU | Наше радио Санкт-Петербург 104.0 FM | `fdff1691-72bc-4cb6-acab-e4a3c686f195` | НАШЕ Радио СПб (`32787102-4a34-432b-8b02-ee16b8815731`) | Identičan normalizovan URL strima (nashe1.hostingradio.ru/nashespb128.mp3) |
| RU | Радио Jazz | `ca9f6464-8c3c-11e8-aa66-52543be04c81` | JAZZ 89.1 FM (`d33dca80-d295-4db6-9753-deabb997e40d`) | Identičan normalizovan URL strima (nashe1.hostingradio.ru/jazz-128.mp3) |
| SI | Ars Tretji program | `5c13ca01-292c-448a-99f9-127a85deffc9` | Radio Ars (RTV Slovenija) (`dwr-si-radio-ars`) | Identičan normalizovan URL strima (mp3.rtvslo.si/ars) |
| SI | ENTER.RADIO | `28264a49-d9bd-4d81-a366-cbf5c7fc2328` | Enter Radio (`dwr-v27-e1fd86613b5267df`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'ENTER.RADIO') |
| SI | Hitradio Center | `dwr-v27-7b887eb8288e0550` | Hitradio Center (`d8ed96be-3c9f-11ea-8dd7-52543be04c81`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'HITRADIO CENTER - Prvi v Sloveniji za hite') |
| SI | Radio 1 | `51db6f1f-9f5c-4c5e-b85e-15f939d1a78a` | Radio 1 (`dwr-v27-ff10827c088e076c`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio1') |
| SI | Radio Aktual | `dwr-v27-31d73df2f28146fd` | Radio Aktual (`ddf8e7fa-42bb-11e9-aa55-52543be04c81`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Aktual') |
| SI | Radio Capris Ex Yu | `dwr-v27-268be19cca785f13` | Radio Capris EX - YU (`06cb136d-a09b-4eac-adbe-e3578e5f5527`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio CAPRIS EXYU!') |
| SI | Radio Celje | `9030dc2d-5d4a-4a9e-9323-22e4f163b0d2` | Radio Celje (`dwr-si-radio-celje`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Celje') |
| SI | Radio Facebook | `dwr-v27-ad48af27c70ee138` | Radio Facebook (`dwr-v27-f307670fe590ca84`) | Neispravan/HTML duplikat aktivne stanice (Non-audio HTTP 200 (text/html)) |
| SI | RADIO NET FM | `9f7f35e8-f0e1-4755-8e64-33248c7f34f4` | Radio NET FM (`dwr-v27-4bc4744402295e05`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'RadioNetFm') |
| SI | Radio Rogla | `dwr-v27-81187927b7604a05` | Radio Rogla (`6ef88e96-e75b-4392-b95b-0cda1e4f0c83`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Rogla - To je ta dober obcutek') |
| SI | Radio Salomon | `dwr-v27-3f52e89938ad03cb` | Radio Salomon (`899754f4-2014-11e9-a80b-52543be04c81`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Salomon') |
| SI | Radio Triglav | `dwr-v27-19deb59390c78a62` | Radio Triglav (`dwr-si-radio-triglav`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'TRIGLAV WEB') |
| SI | Radio Triglav | `961fc154-0601-11e8-ae97-52543be04c81` | Radio Triglav (`dwr-si-radio-triglav`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'TRIGLAV WEB') |
| SI | Radio Triglav | `dwr-v27-bb6149d4c252309e` | Radio Triglav (`dwr-si-radio-triglav`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'TRIGLAV WEB') |
| SI | Radio Veseljak | `dwr-v27-9a0f9dc362a4ea4f` | Radio Veseljak (`9611db09-0601-11e8-ae97-52543be04c81`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'Radio Veseljak') |
| SI | Radio Zeleni | `02a5b599-8a81-4a9e-a89f-c6d8802c8ac7` | Radio Zeleni Val (`dwr-v27-c32ff8c6ff01d492`) | Identičan normalizovan URL strima (jurepeterka.radioca.st) |
| SI | Rock Radio | `dwr-v27-3ca140c9e8e35842` | Rock Radio (`9643d792-0601-11e8-ae97-52543be04c81`) | Potvrđen uživo duplikat iste stanice (identičan ICY naziv 'RACK RADIO HQ') |
| US | ALIENTO DEL CIELO | `6563f259-4c38-42c2-90a8-4e2528b7f787` | Radio Aliento 100.5 FM (`25180f87-8863-4413-b514-754ad3c44a6e`) | Identičan normalizovan URL strima (streams.radio.co/s22a35bf51/listen) |
| US | Beatminerz Radio - DJ Evil Dee and Mr. Walt | `67913c45-6afa-474c-9061-fea49669f77b` | Beatminerz Radio (`262a8209-ff31-4f3f-b1e9-f9dbf9edff7c`) | Identičan normalizovan URL strima (streaming.radio.co/sc4422b9b8/listen) |
| US | Bosanski Radio | `dwr-v27-bb9e8bb716ea3756` | Bosanski Radio (`b7b21b1b-9e17-4867-880c-e3ed712e4ea8`) | Identičan normalizovan URL strima (pegasus.nucast.co.uk:8036) |
| US | Fundamental Broadcasting Network | `96442804-0601-11e8-ae97-52543be04c81` | Fundamental Broadcast Network FBN Radio WOTJ 90.7 Newport, North Carolina (`ef6bb177-3a71-48a0-9d27-f81a2373e318`) | Identičan normalizovan URL strima (ice8.securenetsystems.net/wotj) |
| US | KQTM ESPN 101.7 The Team | `02299b96-b9be-4d8c-87d7-f02faccb40aa` | ESPN Radio 101.7 The TEAM (`33ad7aee-4b7e-4f81-9367-caeb5bbc99fc`) | Identičan normalizovan URL strima (ice8.securenetsystems.net/kqtm) |
| US | KXCI 91.3 FM | `bdcb7cc1-23a4-433e-8989-c735ab957119` | KXCI 91.3 (`143623a6-d84e-4701-a1ac-7dcb382417fe`) | Identičan normalizovan URL strima (kxci.broadcasttool.stream/play) |
| US | Saigon Radio 106.3 FM | `ecca5145-23c8-40e5-a481-310478b9210e` | KALI SAIGON (`e60fbd20-6903-45a8-bb9c-de5e704c3bb4`) | Identičan normalizovan URL strima (ice5.securenetsystems.net/kali) |
| US | Savage Radio KSVG | `090b84d7-c282-4dab-ac4e-ad5898eb25c5` | KSVG - Savage Radio (`9bdf000a-a0fa-4ea7-b1e6-18054c29e0d7`) | Identičan normalizovan URL strima (ksvg.streamguys1.com/live) |
| US | WHAV | `c66fbde6-59bc-4fed-abd7-7eb7889c1f3f` | 97.9 WHAV FM (`b04c2f44-2558-4815-84af-835b120483ca`) | Identičan normalizovan URL strima (whav.streamguys1.com/live) |
| US | WKEM "Kiss 98.5" Montgomery, Alabama | `f9cd8fa2-d751-495a-83b0-610fd69fece6` | Kiss 98.3 (`f0996e0e-aa08-4352-9b3f-87c9e98cefb1`) | Identičan normalizovan URL strima (ice64.securenetsystems.net/wkemlp) |
| US | WMNR Fine Arts Radio | `4cf8dcbf-6c69-4181-9a8f-106606aaa498` | Fine Arts Radio high rat (`fdf66a52-4265-4c56-a673-5137eeed7e78`) | Identičan normalizovan URL strima (wmnr.streamguys1.com/live) |
| US | WPRK 91.5 FM Winter Park, FL | `3370b7cd-4b1f-49d5-92b0-2f9f4bc4da8c` | WPRK: Best in Basement Radio (`01b68ae5-c1fb-4401-8703-84c4040dd95f`) | Identičan normalizovan URL strima (wprk.broadcasttool.stream/stream) |
| US | WVAI 101.3 Jamz | `1871d5ab-d4f6-40d1-a4fe-a89f238e01c8` | WVAI-LP "101.3 Jamz" Charlottesville, Virginia (`733997f1-6495-4a46-9da2-2ddafdd8b98b`) | Identičan normalizovan URL strima (ice64.securenetsystems.net/wvai) |

---

## Dodatak (2026-12-11): Obrada kompletne arhive `EX_YU_radio_stanice.7z` i ispravka Klik FM Kula

- **Ukupno analiziranih fajlova (stanica) u arhivi:** 1.368 (1.255 `.pls`, 92 `.m3u`, 21 `.xspf`; filtrirano 2.672 slučajnih Winamp `AlienWare` plejlist-repova u 3 fajla).
- **Novih uživo potvrđenih i dodatih stanica:** **77** (45 Srbija, 9 BiH, 8 Hrvatska, 6 Dijaspora, 6 KiM, 1 Crna Gora, 1 Slovenija, 1 Grčka).
- **Ukupno odbijenih duplikata:** **511** (56 internih + 241 tačnih URL/host podudaranja + 214 aktivnih mirrora postojećih stanica).
- **Ukupno neispravnih/nedostupnih/odbačenih strimova:** **780** (8 neispravnih URL-ova + 758 nedostupnih/mrtvih + 10 prenamenjenih portova + 3 prazna demo-servera + 1 nepovezana meksička stanica).
- **Klik FM Kula (`a8e12e86-f5f7-4a2b-a122-a4c1248ce834`):** domen `stream.radioklikfm.rs` ne postoji u DNS-u (`NXDOMAIN`); na zvaničnom sajtu `https://radioklikfm.rs/` potvrđen je zvanični aktivni strim `https://radio.dukahosting.com:7046/;` (`icy-name: KLIK FM KULA`, MP3 128 kbps), koji je u bazi već postojao pogrešno zaveden pod državom `Indonesia` bez grada — zapis je ispravljen na `Klik FM Kula`, grad `Kula`, država `Serbia` (`RS`), čime je izbegnuto dupliranje i ukupno ispravljeno **44** stanice.
- **Konačno stanje zajedničkog centralnog kataloga (Windows + Android):** **63.165 stanica**, **233 države**, **3.891 grad**, `gzip_sha256 = ebbb713686db3bc0ccc08a84989682e3139ba613c6283aa5b670fb12356e357f`.

### Spisak svih 77 dodatih radio-stanica iz `EX_YU_radio_stanice.7z`

| # | Naziv stanice | Država | Grad | Kodek / Bitrate | URL strima |
|---:|---|---|---|---|---|
| 1 | RadiYo Active | Bosnia and Herzegovina | Zenica | MP3 128k | http://activezenica.radiokitstream.org/activezenica.mp3 |
| 2 | Radio Alsija | Bosnia and Herzegovina |  | MP3 64k | http://stm1.ifantasy.com.br:7206/ |
| 3 | Big Radio Rock | Bosnia and Herzegovina | Banja Luka | AAC+ 32k | http://rock.bigportal.ba:8100/rock |
| 4 | Div Radio | Bosnia and Herzegovina | Prijedor | AAC+ 64k | https://eliot.vestreams.com/8002/stream |
| 5 | Radio Energy Balkan | Bosnia and Herzegovina | Teslić | MP3 128k | http://stream.ghost.rs.ba/radio/8000/radio.mp3 |
| 6 | K3 Radio | Bosnia and Herzegovina | Prnjavor | MP3 128k | http://s1.mojstream.eu:8164/stream |
| 7 | Radio Kozara | Bosnia and Herzegovina | Gradiška | MP3 128k | http://51.254.61.148:11111/ |
| 8 | Radio Ozrensko Srce | Bosnia and Herzegovina | Doboj | MP3 320k | http://server4p.com:8008/stream |
| 9 | Radio Podrinjska Dolina | Bosnia and Herzegovina | Bratunac | MP3 128k | https://stream.master-dizajn.com/8006/stream |
| 10 | Radio Titograd 3 Narodna | Montenegro | Podgorica | MP3 96k | http://ca3.rcast.net:8054/ |
| 11 | YuCafe Radio | Austria | Salzburg | MP3 320k | http://radio.topstream.net:19310/ |
| 12 | Kitt Radio | Austria | Vienna | MP3 128k | http://kittradio.at:7110/ |
| 13 | Radio Muzičko Blago | France | Paris | MP3 128k | http://stream.iradio.pro:8126/stream |
| 14 | Narodni Radio Milwaukee | United States | Milwaukee | MP3 128k | http://66.70.249.70:5962/stream |
| 15 | Radio Royal | Germany |  | MP3 64k | http://streamplus31.leonex.de:37034/ |
| 16 | Radio Spreča | Germany |  | MP3 128k | http://cast2.name.ba:8123/stream |
| 17 | Radio Blagaj Rijeka | Croatia | Rijeka | MP3 48k | https://stream.zeno.fm/hbvpd3m7sk8uv |
| 18 | Radio Blue Adria | Croatia | Vrsar | MP3 320k | http://s2.radio.co/s5c0d6942f/listen |
| 19 | Radio Emiliopia | Croatia |  | MP3 128k | https://stream.zeno.fm/h68dzh7h4p8uv |
| 20 | Radio Italo Disco | Croatia |  | MP3 128k | https://stream.zeno.fm/2kwttfkaem0uv |
| 21 | Jesus Coming FM - Croatian | Croatia |  | MP3 64k | http://live.jesuscomingfm.com:8078/ |
| 22 | Lanica Radio | Croatia | Zagreb | MP3 128k | http://stream1.srvnetplus.com:8063/ |
| 23 | Prvi Karlovački Radio - Sweet Memories | Croatia | Karlovac | MP3 128k | http://s8.iqstreaming.com:8008/;stream |
| 24 | Radio Usamljeni | Croatia |  | MP3 128k | https://stream.zeno.fm/mhsyd5qt5s8uv |
| 25 | SKAI 92.6 | Greece |  | MP3 64k | http://s1.onweb.gr:8866/ |
| 26 | Radio Gjakova | Kosovo | Gjakova | MP3 128k | http://37.26.69.30:8080/ |
| 27 | Radio K4 Srpski (KFOR) | Kosovo | Priština | MP3 128k | http://fm.radiokfor.com:8090/ |
| 28 | Radio Llapi | Kosovo | Podujevo | MP3 96k | http://radio.1dhe1.com:8555/ |
| 29 | Radio Prishtina | Kosovo | Priština | MP3 192k | http://stream.radio.co/sbe73908d2/listen |
| 30 | Radio Star Gjilan | Kosovo | Gnjilane | MP3 320k | http://radio.1dhe1.com:9400/ |
| 31 | Radio Vala Rinore 94.7 FM | Kosovo | Priština | MP3 128k | http://ca3.rcast.net:8024/stream |
| 32 | Moje Zlatno Srce | Slovenia |  | MP3 128k | https://stream.zeno.fm/3ve4nyddsd0uv |
| 33 | Radio Abe-dabe | Serbia | Niš | MP3 96k | https://stream.zeno.fm/gabnrscr2uhvv |
| 34 | Aleksandar Folk Radio | Serbia | Novi Sad | MP3 128k | https://stream.zeno.fm/k1vgmnsk5a0uv |
| 35 | Aleksandar Krajina Radio | Serbia | Novi Sad | MP3 128k | https://stream.zeno.fm/4c8qw5zu9c0uv |
| 36 | Aleksandar Narodni 2 Radio | Serbia | Novi Sad | MP3 128k | https://stream.zeno.fm/tzg6371rad0uv |
| 37 | Aleksandar Narodni Radio | Serbia | Novi Sad | MP3 128k | https://stream.zeno.fm/ad9mp93m5a0uv |
| 38 | Aleksandar Zabavni Radio | Serbia | Novi Sad | MP3 128k | https://stream.zeno.fm/m1w5khsk5a0uv |
| 39 | Radio Amore | Serbia | Jagodina | MP3 128k | http://213.240.61.21:8000/amore |
| 40 | Naxi City Radio | Serbia | Subotica | MP3 96k | http://109.206.96.34:8560/ |
| 41 | Radio Dijamant | Serbia | Kraljevo | MP3 128k | http://stm1.ifantasy.com.br:7204/ |
| 42 | Radio Fleš | Serbia | Trstenik | MP3 128k | http://stream.iradio.pro:8210/stream |
| 43 | Gold Radio | Serbia | Surdulica | MP3 128k | http://213.239.205.210:8076/stream |
| 44 | Radio Golubinski | Serbia | Golubinje | MP3 128k | http://streamplus10.leonex.de:14190/ |
| 45 | Radio Gora | Serbia | Dragaš | MP3 128k | http://uzivo.radiogora.org:8117/stream |
| 46 | HostingManija Radio | Serbia | Beograd | MP3 128k | http://193.243.169.34:8000/ |
| 47 | Jesus Coming FM - Serbian | Serbia | Beograd | MP3 64k | http://live.jesuscomingfm.com:8404/ |
| 48 | Naxi Joker Radio | Serbia | Čačak | MP3 128k | http://joker96-naxinacional.streaming.rs:8565/ |
| 49 | Karolina Radio Niš | Serbia | Niš | MP3 96k | http://streaming.karolina.rs/karolinanis.mp3 |
| 50 | Karolina Radio Novi Sad | Serbia | Novi Sad | MP3 128k | https://streaming.karolina.rs/karolinanovisad.mp3 |
| 51 | Radio Kolut | Serbia | Sombor | MP3 128k | https://stream.zeno.fm/m7c4n3gxh2zuv |
| 52 | Radio Beočin | Serbia | Beočin | MP3 96k | https://radio.dukahosting.com:7003/ |
| 53 | Muzički Net Radio | Serbia | Novi Sad | MP3 128k | http://stream.iradio.pro:8166/stream |
| 54 | Naxi Dedal Radio | Serbia | Grocka | MP3 128k | http://dedal96-naxinacional.streaming.rs:8570/ |
| 55 | Naxi Xmas Radio | Serbia | Beograd | MP3 128k | http://109.206.96.18:8040/ |
| 56 | Nový Rádio Petrovec 91.4 FM | Serbia | Bački Petrovac | MP3 128k | http://217.17.97.1:18180/ |
| 57 | Radio Report 1 - Hit | Serbia | Niš | MP3 128k | https://stream.zeno.fm/h7az481aam8uv |
| 58 | Radio Report 3 - Akustik | Serbia | Niš | MP3 128k | https://stream.zeno.fm/m2r3dc04bm8uv |
| 59 | Radio Report 6 - Tamburica | Serbia | Niš | MP3 128k | https://stream.zeno.fm/fcpz7r04bm8uv |
| 60 | Radio Report 7 - Grčki | Serbia | Niš | MP3 128k | https://stream.zeno.fm/9zkppv04bm8uv |
| 61 | Radio Report 9 - Džez | Serbia | Niš | MP3 128k | https://stream.zeno.fm/9sz62104bm8uv |
| 62 | Radio Sto Plus | Serbia | Novi Pazar | AAC+ 128k | https://sradio1.ipradio.rs:9000/stream |
| 63 | Radio Song | Serbia | Rekovac | MP3 256k | http://stream1.contrateam.com:8148/stream |
| 64 | Radio Sport Srbija | Serbia | Beograd | AAC 128k | https://stream.zeno.fm/s5qt1qqd468uv |
| 65 | Radio Unikat (Sremica) | Serbia |  | MP3 128k | http://stm1.ifantasy.com.br:7250/ |
| 66 | Radio Živim Da Te Volim | Serbia |  | MP3 128k | http://stm1.ifantasy.com.br:7228/ |
| 67 | Radio Šumadinka | Serbia | Lozovik | MP3 128k | http://video.stream.rs:8026/stream |
| 68 | Radio Tarzan | Serbia |  | MP3 128k | https://stream.zeno.fm/712y9kue31zuv |
| 69 | TDI Radio Bor, Negotin, Zaječar | Serbia | Bor | MP3 128k | http://streaming.tdiradio.com:8000/tdiradiobor.mp3 |
| 70 | TDI Radio Kovin, Smederevo | Serbia | Kovin | MP3 128k | http://streaming.tdiradio.com:8000/tdiradiokovin.mp3 |
| 71 | TDI Radio Kragujevac | Serbia | Kragujevac | MP3 128k | http://streaming.tdiradio.com:8000/tdiradiokragujevac.mp3 |
| 72 | TDI Radio - Top 40 | Serbia | Beograd | MP3 128k | https://streaming.tdiradio.com/top40.mp3 |
| 73 | Radio Tehnomanija | Serbia | Beograd | MP3 128k | http://188.40.95.74:8058/ |
| 74 | Radio V | Serbia | Beograd | MP3 128k | https://stream.zeno.fm/5xvr8v5gtp8uv |
| 75 | Radio Žive Reči | Serbia |  | MP3 128k | https://stream.zeno.fm/tzrffq09e2zuv |
| 76 | Radio Žive Reči 1 | Serbia |  | MP3 128k | https://stream.zeno.fm/2gf2gw7fxzzuv |
| 77 | Radio Žive Reči 2 | Serbia |  | MP3 128k | https://stream.zeno.fm/bhrd4b73g2zuv |
