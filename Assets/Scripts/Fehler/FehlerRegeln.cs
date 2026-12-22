using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace PCBuilder.Fehler
{
    /// <summary>
    /// Ein erkannter Fehler im konkreten Fall: Katalogeintrag, eingesetzte Werte und was
    /// hervorgehoben werden soll.
    /// </summary>
    public class Befund
    {
        public FehlerEintrag eintrag;
        public MontageVersuch versuch;

        /// <summary>Teil, das die Ursache ist, wenn es nicht das gerade eingebaute Teil ist (z. B. die
        /// Grafikkarte auf einem Mainboard, das ins Gehäuse soll). Sonst null.</summary>
        public UnityEngine.GameObject ursacheObjekt;

        // Werte für die Platzhalter {teil}, {ziel}, {ist}, {soll} im Katalogtext.
        public string teil = "", ziel = "", ist = "", soll = "";

        /// <summary>Namensteile von Knoten am Teil, die die Ursache zeigen (z. B. "Contacts").</summary>
        public List<string> knotenAmTeil = new List<string>();
        /// <summary>Namensteile von Knoten am Ziel, die die Ursache zeigen (z. B. "DIMM_A1").</summary>
        public List<string> knotenAmZiel = new List<string>();

        public FehlerKlasse Klasse => eintrag.Klasse;
        public string Titel => eintrag.titel;
        public string Erklaerung => Einsetzen(eintrag.erklaerung);
        public string Loesung => Einsetzen(eintrag.loesung);
        public string Konsequenz => Einsetzen(eintrag.konsequenz);

        public string Einsetzen(string vorlage)
        {
            if (string.IsNullOrEmpty(vorlage)) return "";
            return vorlage.Replace("{teil}", teil).Replace("{ziel}", ziel).Replace("{ist}", ist).Replace("{soll}", soll);
        }
    }

    /// <summary>
    /// Erkennungsmerkmale der Fehler aus dem Fehlerkatalog. Jede Regel gehört zu genau einer
    /// Katalog-id. Regeln für Klasse 1 und 2 laufen vor dem Einrasten (<see cref="VorMontage"/>),
    /// Regeln für Klasse 3 nach dem Einbau auf dem aktualisierten Bauzustand (<see cref="NachEinbau"/>).
    /// </summary>
    public class FehlerRegeln
    {
        private readonly TeileDaten teile;
        private readonly Fehlerkatalog katalog;

        public FehlerRegeln(TeileDaten teile, Fehlerkatalog katalog)
        {
            this.teile = teile;
            this.katalog = katalog;
        }

        // ------------------------------------------------------------ Klasse 1 und 2

        public List<Befund> VorMontage(MontageVersuch v, BauZustand z)
        {
            var befunde = new List<Befund>();
            void Add(Befund b) { if (b != null) befunde.Add(b); }

            var board = teile.Finde<TeileDaten.Mainboard>(v.zielTeilId);
            var gehaeuse = FindeGehaeuseVon(v.zielTeilId, z);

            // RAM
            var ram = teile.Finde<TeileDaten.Ram>(v.teilId);
            if (ram != null && board != null && ram.memoryType != board.memoryType)
            {
                var slot = board.ramSlots.FirstOrDefault(s => s.snap == v.zielSnap);
                Add(Neu("ram_falscher_typ", v, ram.name, board.name, ram.memoryType, board.memoryType,
                    new[] { "Contacts" }, new[] { slot != null ? "DIMM_" + slot.label : "DIMM_" }));
            }

            // CPU
            var cpu = teile.Finde<TeileDaten.Cpu>(v.teilId);
            if (cpu != null && board != null)
            {
                if (cpu.socket != board.socket)
                    Add(Neu("cpu_falscher_sockel", v, cpu.name, board.name, cpu.socket, board.socket,
                        new[] { "Pins", "Pads" }, new[] { "Socket_" }));
                else if (v.Hat(Merkmal.Verdreht))
                    Add(Neu("cpu_falsch_ausgerichtet", v, cpu.name, board.name, "", "",
                        new[] { "Substrate" }, new[] { "Socket_" }));
            }

            // CPU-Kühler
            var kuehler = teile.Finde<TeileDaten.Kuehler>(v.teilId);
            if (kuehler != null && board != null && v.zielSnap == board.cpuCoolerSnap)
            {
                if (!string.IsNullOrEmpty(v.variante) && !string.IsNullOrEmpty(board.coolerMountKit) && v.variante != board.coolerMountKit)
                    Add(Neu("kuehler_falsche_halterung", v, kuehler.name, board.name, v.variante, board.coolerMountKit,
                        new[] { "Mount" }, new[] { "Socket_" }));
                else if (IstZuHoch(kuehler, gehaeuse))
                    Add(KuehlerZuHoch(v, kuehler, gehaeuse));
                else
                {
                    if (v.Hat(Merkmal.Schutzfolie))
                        Add(Neu("schutzfolie_kuehler", v, kuehler.name, board.name, "", "",
                            new[] { "Coldplate" }, new string[0]));
                    if (!z.Ist(Zustand.WaermeleitpasteAufgetragen) && !v.Hat(Merkmal.MitWaermeleitpaste))
                        Add(Neu("waermeleitpaste_fehlt", v, kuehler.name, board.name, "", "",
                            new[] { "Coldplate" }, new[] { "Socket_" }));
                }
            }

            // Lüfterkabel des CPU-Kühlers an einem Mainboard-Lüfteranschluss
            if (kuehler != null && board != null)
            {
                var header = board.fanHeaders.FirstOrDefault(h => h.snap == v.zielSnap);
                if (header != null && !string.IsNullOrEmpty(kuehler.fanHeader) && header.label != kuehler.fanHeader)
                    Add(Neu("cpu_luefter_falscher_header", v, kuehler.name, board.name, header.label, kuehler.fanHeader,
                        new[] { "Fan_Cable" }, new[] { v.zielSnap }));
            }

            // Grafikkarte
            var gpu = teile.Finde<TeileDaten.Gpu>(v.teilId);
            if (gpu != null && board != null)
            {
                var slot = board.pcieSlots.FirstOrDefault(s => s.snap == v.zielSnap);
                if (slot != null && SlotBreite(gpu.pcieConnector) > SlotBreite(slot.size))
                    Add(Neu("gpu_falscher_slot", v, gpu.name, board.name, gpu.pcieConnector, slot.size,
                        new[] { "Contacts" }, new[] { PcieKnoten(slot) }));
                else if (GpuPasstNicht(v, gpu, gehaeuse) is Befund passtNicht)
                    Add(passtNicht);
                else
                {
                    var psu = z.FindeTeil<TeileDaten.Netzteil>(teile);
                    if (psu != null && gpu.recommendedPsuW > psu.wattage)
                        Add(Neu("netzteil_zu_schwach", v, gpu.name, psu.name, psu.wattage.ToString(), gpu.recommendedPsuW.ToString(),
                            new string[0], new string[0]));
                }
            }

            // Netzteil, wenn die Grafikkarte schon drin ist
            var netzteil = teile.Finde<TeileDaten.Netzteil>(v.teilId);
            if (netzteil != null)
            {
                foreach (var e in z.Einbauten)
                {
                    var g = teile.Finde<TeileDaten.Gpu>(e.teilId);
                    if (g != null && g.recommendedPsuW > netzteil.wattage)
                    {
                        Add(Neu("netzteil_zu_schwach", v, g.name, netzteil.name, netzteil.wattage.ToString(), g.recommendedPsuW.ToString(),
                            new string[0], new string[0]));
                        break;
                    }
                }
            }

            // M.2-SSD
            var ssd = teile.Finde<TeileDaten.Speicher>(v.teilId);
            if (ssd != null && board != null)
            {
                var slot = board.m2Slots.FirstOrDefault(s => s.snap == v.zielSnap);
                if (slot != null)
                {
                    if (!string.IsNullOrEmpty(ssd.m2Size) && !slot.sizes.Contains(ssd.m2Size))
                        Add(Neu("m2_falsche_groesse", v, ssd.name, board.name, ssd.m2Size, string.Join(", ", slot.sizes),
                            new[] { "Contacts" }, new[] { M2Knoten(slot) }));
                    else if (ssd.type == "m2_sata" && !slot.sata)
                        Add(Neu("m2_sata_in_nvme_slot", v, ssd.name, board.name, "", "",
                            new string[0], new[] { M2Knoten(slot) }));
                }
            }

            // Mainboard ins Gehäuse
            var neuesBoard = teile.Finde<TeileDaten.Mainboard>(v.teilId);
            var zielGehaeuse = teile.Finde<TeileDaten.Gehaeuse>(v.zielTeilId);
            if (neuesBoard != null && zielGehaeuse != null)
            {
                if (zielGehaeuse.motherboardSupport.Count > 0 && !zielGehaeuse.motherboardSupport.Contains(neuesBoard.formFactor))
                    Add(Neu("mainboard_formfaktor", v, neuesBoard.name, zielGehaeuse.name, neuesBoard.formFactor,
                        string.Join(", ", zielGehaeuse.motherboardSupport), new[] { "PCB" }, new string[0]));
                else if (!z.Ist(Zustand.AbstandshalterMontiert))
                    Add(Neu("abstandshalter_fehlen", v, neuesBoard.name, zielGehaeuse.name, "", "",
                        new[] { "Mount_" }, new string[0]));

                // Das Mainboard darf auch außerhalb des Gehäuses bestückt werden. Was schon darauf
                // sitzt, muss deshalb beim Einsetzen ins Gehäuse passen.
                foreach (var e in z.An(neuesBoard.id))
                {
                    Add(GpuPasstNicht(v, teile.Finde<TeileDaten.Gpu>(e.teilId), zielGehaeuse, e.teilObjekt));
                    var k = teile.Finde<TeileDaten.Kuehler>(e.teilId);
                    if (IstZuHoch(k, zielGehaeuse) && e.zielSnap == neuesBoard.cpuCoolerSnap)
                        Add(KuehlerZuHoch(v, k, zielGehaeuse, e.teilObjekt));
                }
            }

            // Kabelstecker
            var kabel = teile.Finde<TeileDaten.Kabel>(v.teilId);
            if (kabel != null)
            {
                var stecker = kabel.plugs.FirstOrDefault(p => p.node == v.variante);
                string anschluss = AnschlussTyp(v.zielTeilId, v.zielSnap);
                if (stecker != null && anschluss != null && stecker.matesWith != anschluss)
                    Add(Neu("stecker_falsch", v, kabel.name, v.zielSnap, Lesbar(stecker.matesWith), Lesbar(anschluss),
                        new[] { stecker.node }, new[] { v.zielSnap.Replace("Snap_", "") }));
            }

            // Klasse 1 zuerst: wenn das Teil gar nicht passt, sind Warnungen der Klasse 2 egal.
            if (befunde.Any(b => b.Klasse == FehlerKlasse.PhysischUnmoeglich))
                befunde.RemoveAll(b => b.Klasse != FehlerKlasse.PhysischUnmoeglich);
            return befunde;
        }

        // ------------------------------------------------------------ Klasse 3

        /// <summary>Prüft nach dem Einbau. Der Einbau muss schon im Bauzustand stehen.</summary>
        public List<Befund> NachEinbau(MontageVersuch v, BauZustand z)
        {
            var befunde = new List<Befund>();
            void Add(Befund b) { if (b != null) befunde.Add(b); }

            var board = teile.Finde<TeileDaten.Mainboard>(v.zielTeilId);

            // RAM: Kanäle, empfohlene Slots, Geschwindigkeit
            var ram = teile.Finde<TeileDaten.Ram>(v.teilId);
            if (ram != null && board != null && board.ramSlots.Count > 0)
            {
                var belegt = board.ramSlots.Where(s => z.IsBelegtMitRam(board.id, s.snap, teile)).ToList();
                var empfohlen = board.ramSlots.OrderBy(s => s.installOrder).Take(belegt.Count).ToList();
                bool ideal = belegt.Count > 0 && belegt.All(s => empfohlen.Contains(s));

                if (!ideal && belegt.Count == 2 && belegt[0].channel == belegt[1].channel)
                    Add(Neu("ram_single_channel", v, ram.name, board.name, belegt[0].channel,
                        string.Join(" und ", empfohlen.Select(s => s.label)),
                        new string[0], belegt.Select(s => "DIMM_" + s.label).ToArray()));
                else if (!ideal && belegt.Count == 1)
                    Add(Neu("ram_nicht_empfohlener_slot", v, ram.name, board.name, belegt[0].label, empfohlen[0].label,
                        new string[0], new[] { "DIMM_" + empfohlen[0].label }));

                // Nur beim ersten Riegel melden, sonst käme der Hinweis für jeden Riegel.
                var cpu = FindeCpuAuf(board.id, z);
                if (cpu != null && belegt.Count == 1)
                {
                    int max = ram.memoryType == "DDR5" ? cpu.ddr5MaxSpeedMhz : cpu.ddr4MaxSpeedMhz;
                    if (max > 0 && ram.speedMhz > max)
                        Add(Neu("ram_zu_schnell", v, ram.name, cpu.name, ram.speedMhz.ToString(), max.ToString(),
                            new string[0], new string[0]));
                }
            }

            // CPU nach dem RAM eingebaut: Geschwindigkeit ebenfalls prüfen
            var neueCpu = teile.Finde<TeileDaten.Cpu>(v.teilId);
            if (neueCpu != null && board != null)
            {
                foreach (var e in z.An(board.id))
                {
                    var r = teile.Finde<TeileDaten.Ram>(e.teilId);
                    if (r == null) continue;
                    int max = r.memoryType == "DDR5" ? neueCpu.ddr5MaxSpeedMhz : neueCpu.ddr4MaxSpeedMhz;
                    if (max > 0 && r.speedMhz > max)
                    {
                        Add(Neu("ram_zu_schnell", v, r.name, neueCpu.name, r.speedMhz.ToString(), max.ToString(),
                            new string[0], new string[0]));
                        break;
                    }
                }
            }

            // Grafikkarte im schwächer angebundenen Slot
            var gpu = teile.Finde<TeileDaten.Gpu>(v.teilId);
            if (gpu != null && board != null)
            {
                var slot = board.pcieSlots.FirstOrDefault(s => s.snap == v.zielSnap);
                if (slot != null && slot.lanes < gpu.pcieLanes)
                {
                    var besser = board.pcieSlots.FirstOrDefault(s => s.lanes > slot.lanes
                        && SlotBreite(s.size) >= SlotBreite(gpu.pcieConnector) && !z.IstBelegt(board.id, s.snap));
                    if (besser != null)
                        Add(Neu("gpu_nicht_im_cpu_slot", v, gpu.name, board.name, slot.lanes.ToString(), gpu.pcieLanes.ToString(),
                            new string[0], new[] { PcieKnoten(besser) }));
                }
            }

            // NVMe-SSD im langsameren Slot
            var ssd = teile.Finde<TeileDaten.Speicher>(v.teilId);
            if (ssd != null && board != null && ssd.type == "m2_nvme")
            {
                var slot = board.m2Slots.FirstOrDefault(s => s.snap == v.zielSnap);
                float ssdGen = PcieGen(ssd.interfaceName);
                if (slot != null && ssdGen > Gen(slot.pcieGen))
                {
                    var besser = board.m2Slots.FirstOrDefault(s => Gen(s.pcieGen) > Gen(slot.pcieGen)
                        && s.sizes.Contains(ssd.m2Size) && !z.IstBelegt(board.id, s.snap));
                    if (besser != null)
                        Add(Neu("m2_langsamer_slot", v, ssd.name, board.name, Zahl(ssdGen), slot.pcieGen,
                            new string[0], new[] { M2Knoten(besser) }));
                }
            }

            // Gehäuselüfter falsch herum
            var luefter = teile.Finde<TeileDaten.Luefter>(v.teilId);
            var gehaeuse = teile.Finde<TeileDaten.Gehaeuse>(v.zielTeilId);
            if (luefter != null && gehaeuse != null && v.Hat(Merkmal.Umgedreht))
            {
                var platz = gehaeuse.fanMounts.FirstOrDefault(m => m.snap == v.zielSnap);
                if (platz != null)
                {
                    bool rein = platz.airflow == "intake";
                    Add(Neu("luefter_falsche_richtung", v, luefter.name, gehaeuse.name,
                        rein ? "Luft hinausbläst" : "Luft hineinsaugt",
                        rein ? "frische Luft hineinsaugen" : "warme Luft hinausblasen",
                        new[] { "Frame" }, new string[0]));
                }
            }

            return befunde;
        }

        // ------------------------------------------------------------ Hilfen

        private Befund Neu(string id, MontageVersuch v, string teil, string ziel, string ist, string soll,
                           IEnumerable<string> knotenAmTeil, IEnumerable<string> knotenAmZiel)
        {
            var eintrag = katalog.Finde(id);
            if (eintrag == null)
            {
                UnityEngine.Debug.LogWarning($"Fehler-Feedback: '{id}' fehlt im Fehlerkatalog.");
                return null;
            }
            return new Befund
            {
                eintrag = eintrag,
                versuch = v,
                teil = teil ?? "",
                ziel = ziel ?? "",
                ist = ist ?? "",
                soll = soll ?? "",
                knotenAmTeil = knotenAmTeil.Where(k => !string.IsNullOrEmpty(k)).ToList(),
                knotenAmZiel = knotenAmZiel.Where(k => !string.IsNullOrEmpty(k)).ToList()
            };
        }

        /// <summary>
        /// Das Gehäuse, um das es beim Einbau am Ziel-Teil geht: das Ziel selbst oder das Gehäuse, in
        /// dem es eingebaut ist. Sonst ein Gehäuse, das selbst als Einbau gemeldet wurde.
        /// </summary>
        private TeileDaten.Gehaeuse FindeGehaeuseVon(string zielTeilId, BauZustand z)
        {
            var ziel = teile.Finde<TeileDaten.Gehaeuse>(zielTeilId);
            if (ziel != null) return ziel;
            foreach (var e in z.Einbauten)
            {
                if (e.teilId != zielTeilId) continue;
                var gehaeuse = teile.Finde<TeileDaten.Gehaeuse>(e.zielTeilId);
                if (gehaeuse != null) return gehaeuse;
            }
            return z.FindeTeil<TeileDaten.Gehaeuse>(teile);
        }

        private static bool IstZuHoch(TeileDaten.Kuehler kuehler, TeileDaten.Gehaeuse gehaeuse) =>
            kuehler != null && gehaeuse != null && gehaeuse.maxCpuCoolerHeightMm > 0 && kuehler.heightMm > gehaeuse.maxCpuCoolerHeightMm;

        /// <summary>Befund, wenn die Grafikkarte zu hoch oder zu lang für das Gehäuse ist, sonst null.</summary>
        private Befund GpuPasstNicht(MontageVersuch v, TeileDaten.Gpu gpu, TeileDaten.Gehaeuse gehaeuse, UnityEngine.GameObject ursache = null)
        {
            if (gpu == null || gehaeuse == null) return null;
            Befund b = null;
            if (gehaeuse.expansionSlotProfile == "low_profile" && gpu.profile != "low_profile")
                b = Neu("gpu_volle_hoehe", v, gpu.name, gehaeuse.name, "", "", new[] { "Bracket_FullHeight", "Shroud" }, new string[0]);
            else if (gehaeuse.maxGpuLengthMm > 0 && gpu.lengthMm > gehaeuse.maxGpuLengthMm)
                b = Neu("gpu_zu_lang", v, gpu.name, gehaeuse.name, Zahl(gpu.lengthMm), Zahl(gehaeuse.maxGpuLengthMm),
                    new[] { "Shroud" }, new string[0]);
            if (b != null) b.ursacheObjekt = ursache;
            return b;
        }

        private Befund KuehlerZuHoch(MontageVersuch v, TeileDaten.Kuehler kuehler, TeileDaten.Gehaeuse gehaeuse, UnityEngine.GameObject ursache = null)
        {
            var b = Neu("kuehler_zu_hoch", v, kuehler.name, gehaeuse.name, Zahl(kuehler.heightMm), Zahl(gehaeuse.maxCpuCoolerHeightMm),
                new string[0], new string[0]);
            if (b != null) b.ursacheObjekt = ursache;
            return b;
        }

        private TeileDaten.Cpu FindeCpuAuf(string boardId, BauZustand z)
        {
            foreach (var e in z.An(boardId))
            {
                var cpu = teile.Finde<TeileDaten.Cpu>(e.teilId);
                if (cpu != null) return cpu;
            }
            return null;
        }

        /// <summary>Typ des Anschlusses an einem Snap, so geschrieben wie "matesWith" in parts.json.</summary>
        private string AnschlussTyp(string zielTeilId, string snap)
        {
            var board = teile.Finde<TeileDaten.Mainboard>(zielTeilId);
            if (board != null)
            {
                var a = board.powerConnectors.FirstOrDefault(p => p.snap == snap) ?? board.headers.FirstOrDefault(h => h.snap == snap);
                if (a != null) return a.type;
                if (board.fanHeaders.Any(h => h.snap == snap)) return "fan_header";
            }
            var psu = teile.Finde<TeileDaten.Netzteil>(zielTeilId);
            if (psu != null)
            {
                var s = psu.sockets.FirstOrDefault(x => x.snaps.Contains(snap));
                if (s != null) return "psu_socket:" + s.type;
            }
            var gpu = teile.Finde<TeileDaten.Gpu>(zielTeilId);
            if (gpu != null)
            {
                var p = gpu.powerConnectors.FirstOrDefault(x => x.snap == snap);
                if (p != null) return "gpu_power:" + p.type;
            }
            return null;
        }

        private static readonly Dictionary<string, string> Namen = new Dictionary<string, string>
        {
            { "power_atx24", "ATX 24-Pin (Mainboard)" },
            { "power_eps8", "EPS 8-Pin (CPU)" },
            { "power_eps4", "EPS 4-Pin (CPU)" },
            { "fan_header", "Lüfteranschluss" },
            { "front_panel_header", "Front-Panel" },
            { "audio_header", "Front-Audio" },
            { "usb2_header", "USB 2.0" },
            { "usb3_header", "USB 3.0" },
            { "usbc_header", "USB-C" },
            { "rgb_header", "RGB" },
        };

        private static string Lesbar(string typ)
        {
            if (string.IsNullOrEmpty(typ)) return "";
            if (Namen.TryGetValue(typ, out var name)) return name;
            int doppelpunkt = typ.IndexOf(':');
            string art = doppelpunkt >= 0 ? typ.Substring(0, doppelpunkt) : typ;
            string stecker = doppelpunkt >= 0 ? typ.Substring(doppelpunkt + 1).Replace('_', ' ') : "";
            switch (art)
            {
                case "psu_socket": return $"Netzteil {stecker}";
                case "gpu_power": return $"Grafikkarte {stecker}";
                default: return typ.Replace('_', ' ');
            }
        }

        private static int SlotBreite(string groesse)
        {
            if (string.IsNullOrEmpty(groesse)) return 0;
            int.TryParse(groesse.TrimStart('x', 'X'), out int breite);
            return breite;
        }

        private static float Gen(string gen)
        {
            float.TryParse(gen, NumberStyles.Float, CultureInfo.InvariantCulture, out float wert);
            return wert;
        }

        private static float PcieGen(string schnittstelle)
        {
            var m = Regex.Match(schnittstelle ?? "", @"PCIe\s*(\d+(\.\d+)?)");
            return m.Success ? Gen(m.Groups[1].Value) : 0f;
        }

        private static string Zahl(float wert) => wert.ToString("0.#", CultureInfo.GetCultureInfo("de-AT"));

        // Knotennamen der Slots im Mainboard-Modell: "PCIe_4_x16", "M2_0_Slot".
        private static string PcieKnoten(TeileDaten.PcieSlot slot) => slot.snap.Replace("Snap_", "") + "_";
        private static string M2Knoten(TeileDaten.M2Slot slot) => slot.snap.Replace("Snap_", "") + "_Slot";
    }

    internal static class BauZustandErweiterung
    {
        public static bool IsBelegtMitRam(this BauZustand z, string boardId, string snap, TeileDaten teile)
        {
            foreach (var e in z.An(boardId))
                if (e.zielSnap == snap && teile.Finde<TeileDaten.Ram>(e.teilId) != null)
                    return true;
            return false;
        }
    }
}
