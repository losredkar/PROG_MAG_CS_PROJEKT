using System;
using System.Reflection;
using System.Threading.Channels;
using System.Threading.Tasks;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Inventura
{
    public enum IzbirniMeni
    {
        Izhod1 = 0,
        IzpisUporabnikov = 1,
        DodajanjeUporabnika = 2,
        BrisanjeUporabnika = 3,
        UrejanjeUporabnika = 4,
        IzpisProsteOpreme = 5,
        IzpisOpremeUporabnika = 6,
        DodelitevOpreme = 7,
        DodajanjeOpreme = 8,
        IzpisVseOpreme = 9,
        Izhod = 10
    }
    public class ShrambaPodatkov<T>
    {
        public List<T> Uporabniki { get; set; } = new List<T>();
        public List<Sredstvo> Oprema { get; set; } = new List<Sredstvo>();
    }
    public sealed class Inventar {
        private static Inventar i;
        public static Inventar Instance => i ??= new Inventar();

        // seznam oseb + slovar opreme + inventarne
        private Dictionary<string, Sredstvo> vsaOprema = new Dictionary<string, Sredstvo>();
        private List<Oseba> uporabniki = new List<Oseba>();

        // 2. Nalozimo podatke ---> klici v main ko se zazene program da se nalozijo podatki ki ze shranjeni
        public async Task NaloziPodatkeAsync()
        {
            if (!File.Exists("inventura_baza.json")) return;

            try
            {
                string json = await File.ReadAllTextAsync("inventura_baza.json");
                var opcije = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                   
                };
                var uvoz = JsonSerializer.Deserialize<ShrambaPodatkov<Oseba>> (json, opcije);
                if (uvoz != null)
                {
                    this.uporabniki = uvoz.Uporabniki ?? new List<Oseba>();
                    this.vsaOprema = uvoz.Oprema?.ToDictionary(s => s.InventarnaStevilka, s => s)
                                     ?? new Dictionary<string, Sredstvo>();

                    // relinking
                    // Gremo cez opremo--> ce ima oprema lastnik mu poiscemo pravega originalnega in ga nastavimo 
                   
                    foreach (var sredstvo in vsaOprema.Values)
                    {
                        if (sredstvo.Lastnik != null)
                        {
                            // Poiscemo uporabnika
                            var praviLastnik = uporabniki.FirstOrDefault(u =>
                                u.Ime == sredstvo.Lastnik.Ime &&
                                u.Priimek == sredstvo.Lastnik.Priimek);

                            if (praviLastnik != null)
                            {
                                sredstvo.Lastnik = praviLastnik;
                            }
                            else
                            {
                                // Če uporab ne najdemo resetiramo lastnistvo
                                sredstvo.Lastnik = null;
                                sredstvo.JeDodeljeno = false;
                            }
                        }
                    }
                    Console.WriteLine($"[...Podatki naloženi: {uporabniki.Count} uporabnikov, {vsaOprema.Count} kosov opreme...]");
                }
            }
            catch (Exception ex) { Console.WriteLine($"[Napaka pri nalaganju: {ex.Message}]"); }
        }

        private Inventar() { }

        public void DodajSredstvo(Sredstvo s)
        { 
            vsaOprema.Add(s.InventarnaStevilka, s);
        } 
        public void UstvariSredstvo() {
            try
            {
                Console.WriteLine("Vnesite podatke o sredstvu:");
                Console.WriteLine("Vnesite vrsto sredstva (prenosnik, zaslon, stacionarni):");
                string vrsta = Console.ReadLine();

                Console.WriteLine("Inventarna številka:");
                string inv = Console.ReadLine();

                if (vsaOprema.ContainsKey(inv))
                {
                    Console.WriteLine($"\nNAPAKA: Sredstvo z inventarno številko {inv} že obstaja!");
                }
                else
                {

                    Console.WriteLine("Proizvajalec:");
                    string pro = Console.ReadLine();

                    Console.WriteLine("Model:");
                    string mod = Console.ReadLine();

                    int vel = 0, ram = 0, pom = 0;

                    // Vprašamo samo za tisto, kar tip dejansko potrebuje
                    if (vrsta == "prenosnik" || vrsta == "zaslon")
                    {
                        Console.WriteLine("Velikost zaslona (v palcih):");
                        int.TryParse(Console.ReadLine(), out vel);
                    }

                    if (vrsta == "prenosnik" || vrsta == "stacionarni")
                    {
                        Console.WriteLine("RAM (GB):");
                        int.TryParse(Console.ReadLine(), out ram);
                        Console.WriteLine("Pomnilnik (GB):");
                        int.TryParse(Console.ReadLine(), out pom);
                    }

                    Sredstvo novo = SredstvoFactory.Kreiraj(vrsta, inv, mod, pro, vel, ram, pom);
                    DodajSredstvo(novo);
                    Console.WriteLine("Sredstvo uspešno dodano v inventar.");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Napaka: {ex.Message}");
            }



        }
        public void DodeliSredstvoOsebi() {
            var prostaOprema = vsaOprema.Values.Where(s => !s.JeDodeljeno).ToList();
            if (prostaOprema.Count == 0)
            {
                Console.WriteLine("Ni proste opreme za dodelitev!!");
            }
            else
                
            {
                Console.WriteLine("SEZNAM NEDODELJENE OPREME");
                foreach (var s in prostaOprema)
                {
                    Console.WriteLine(s.PridobiOpis());
                }
                Console.Write("Vnesite inventarno številko opreme za dodelitev: ");
                string inventarna = Console.ReadLine();
                if (!vsaOprema.ContainsKey(inventarna))
                {
                    Console.WriteLine("NAPAKA: Sredstvo s to številko ne obstaja.");
                }
                else{
                    Sredstvo izbranoSredstvo = vsaOprema[inventarna];
                    if (izbranoSredstvo.JeDodeljeno)
                    {
                        Console.WriteLine($"NAPAKA: To sredstvo je že dodeljeno osebi {izbranoSredstvo.Lastnik.Ime} {izbranoSredstvo.Lastnik.Priimek}. Najprej sprostite opremo!");
                    }
                    else {
                        IzpisiVseOsebe();
                        Console.Write("\nVnesite ime: ");
                        string ime = Console.ReadLine();
                        Console.Write("Vnesite priimek: ");
                        string priimek = Console.ReadLine();
                        var oseba = uporabniki.FirstOrDefault(o => o.Ime.Equals(ime, StringComparison.OrdinalIgnoreCase) && o.Priimek.Equals(priimek, StringComparison.OrdinalIgnoreCase));
                        if (oseba == null)
                        {
                            Console.WriteLine("NAPAKA: Oseba ne obstaja.");
                        }
                        else {
                            izbranoSredstvo.Lastnik = oseba;
                            izbranoSredstvo.JeDodeljeno = true;
                            Console.WriteLine($"\nUSPEŠNO: Sredstvo {izbranoSredstvo.PridobiOpis()} je bilo dodeljeno osebi {oseba.Ime} {oseba.Priimek}.");
                        }
                    }
                }
            }

        }
        public void DodajOsebo() {
            Console.Write("Vnesite ime:");
            var ime = Console.ReadLine();
            Console.Write("Vnesite priimek:");
            var priimek = Console.ReadLine();
            Console.WriteLine("Ali je oseba študent? Vnesite 'DA', če je. Vnesite 'NE', če ni");
            var student = Console.ReadLine();
            if (student == "DA")
            {
                var vsiRednoZaposleni = uporabniki.Where(o => o.JeStudent == false).ToList();
                if (vsiRednoZaposleni.Any())
                {
                    Console.WriteLine("Izpisujem seznam redno zaposlenih");
                    foreach (var a in vsiRednoZaposleni)
                    {
                        a.IzpisiPodatke();
                    }
                    Console.WriteLine("Vnesite ime vodje s seznama");
                    var imeV = Console.ReadLine();
                    Console.WriteLine("Vnesite priimek vodje s seznama");
                    var priimekV = Console.ReadLine();
                    foreach (var b in vsiRednoZaposleni)
                    {
                        if (b.Ime == imeV && b.Priimek == priimekV)
                        {
                            Console.WriteLine("Vodja najden. Dodan uporabnik.");
                            uporabniki.Add(new Student(ime.ToString(), priimek.ToString(), b));
                            break;

                        }
                        else
                        {
                            Console.WriteLine("Vodja ne obstaja! Študent ne more obstajati brez vodje.");

                        }
                    }
                }
                else
                {

                    Console.WriteLine("Študent ne more obstajati brez vodje! Najprej dodaj vodjo!");
                }

            }
            else if (student == "NE")
            {
                uporabniki.Add(new RednoZaposleni(ime.ToString(), priimek.ToString()));
                Console.WriteLine("Uporabnik dodan.");

            }
            else {
                Console.WriteLine("NAPAKA!");
            }

        }
        public void IzbrisiOsebo() {
            if (uporabniki.Count == 0) {
                return;
            }
            IzpisiVseOsebe();
            var oseba = this.PreberiImePriimek();
            Oseba o = NajdiOsebo(oseba.ime, oseba.priimek);

            if (o != null)
            {
                var opremaOsebe = vsaOprema.Values.Where(s => s.Lastnik == o);
                foreach (var s in opremaOsebe)
                {
                    s.JeDodeljeno = false;
                    s.Lastnik = null;
                }
                uporabniki.Remove(o);
                Console.WriteLine($"Uporabnik {o.Ime} {o.Priimek} je bil izbrisan, njegova oprema pa je zdaj prosta.");
            }
            else {
                Console.WriteLine("NAPAKA: Oseba ne obstaja!");
            }
        }
        public void IzpisiOpremoOsebe() {

            if (uporabniki.Count == 0)
            {
                Console.WriteLine($"Imenik je prazen!");
            }
            else
            {
                IzpisiVseOsebe();
                var vnos = PreberiImePriimek();
                Oseba o = NajdiOsebo(vnos.ime, vnos.priimek);

                if (o == null)
                {
                    Console.WriteLine($"Oseba {vnos.ime} {vnos.priimek} ni bila najdena.");
                }
                else
                {
                    var opremaOsebe = vsaOprema.Values.Where(s => s.Lastnik == o).ToList();
                    if (opremaOsebe.Count != 0)
                    {
                        Console.WriteLine($"Vsa oprema osebe {o.Ime} {o.Priimek} je:");
                        foreach (var s in opremaOsebe)
                        {
                            Console.WriteLine(s.PridobiOpis());
                        }
                    }
                    else
                    {
                        Console.WriteLine($"Osebi {o.Ime} {o.Priimek} ni dodeljeno nobeno sredstvo.");

                    }

                }
            }
        }

        public void IzpisiVseOsebe() {

            if (uporabniki.Count != 0)
            {
                foreach (var o in uporabniki)
                {
                    o.IzpisiPodatke();
                }
            }
            else {
                Console.WriteLine("Imenik ne vsebuje uporabnikov.");
            }
        }
        public Oseba NajdiOsebo(string ime, string priimek)
        {
            return uporabniki.FirstOrDefault(o => o.Ime.Equals(ime, StringComparison.OrdinalIgnoreCase) && o.Priimek.Equals(priimek, StringComparison.OrdinalIgnoreCase));
        }
        public void IzpisiVsoOpremo() {
            if (vsaOprema.Count == 0)
            {
                Console.WriteLine("Inventar sredstev je prazen.");
            }
            else {
                Console.WriteLine("INVENTAR SREDSTEV");
                foreach (var s in vsaOprema.Values){
                    // polimorfizem --> izpise se pravi razred/funkcija
                    Console.WriteLine(s.PridobiOpis());
                    if (s is IMaRacKomponente komponente)
                    {
                        Console.Write($" [Specifikacije: {komponente.PridobiSpecifikacije()}]\n");
                    }
                }
            }
        }
        private (string ime, string priimek) PreberiImePriimek()
        {
            Console.Write("Vnesite ime: ");
            string ime = Console.ReadLine() ?? "";

            Console.Write("Vnesite priimek: ");
            string priimek = Console.ReadLine() ?? "";

            return (ime, priimek);
        }
        public void IzpisiNedodeljeno()
        {
            var nedodeljenaOprema = vsaOprema.Values.Where(s => !s.JeDodeljeno).ToList();
            if (nedodeljenaOprema.Count == 0)
            {
                Console.WriteLine("Ni nobene nedodeljene opreme.");
            }
            else
            {
                Console.WriteLine("Seznam proste (nedodeljene) opreme:");
                foreach (var s in nedodeljenaOprema)
                {
                    Console.WriteLine(s.PridobiOpis());
                }
            }
        }
        public Oseba NajdiLastnika(string inventarna) {
            var sredstvo = vsaOprema[inventarna];
            return sredstvo.Lastnik;
        }

        public async Task ShraniPodatkeAsync()
        {
            try
            {
                Console.WriteLine("[...Shranjevanje v bazo...]");

                // Nastavitve, da JSON razume dedovanje (polimorfizem)
                var opcije = new JsonSerializerOptions { 
                    WriteIndented = true, 
                    // da se upostevajo json derrived atributi
                    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

                // Simuliramo zamudo baze, da se vidi asinhrono delovanje
                await Task.Delay(1500);

                // Ustvarimo objekt za shranjevanje (vse sezname)
                var zaIzvoz = new ShrambaPodatkov<Oseba>
                {
                    Uporabniki = this.uporabniki,
                    Oprema = vsaOprema.Values.ToList()
                };
                string json = JsonSerializer.Serialize(zaIzvoz, opcije);

                // Asinhroni zapis v datoteko (hkratno programiranje)
                await File.WriteAllTextAsync("inventura_baza.json", json);
                Console.WriteLine("[...Podatki uspešno shranjeni: inventura_baza.json...]\n");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[err:: {ex.Message}]");
            }
        }

    }
    [JsonDerivedType(typeof(Student), typeDiscriminator: "student")]
    [JsonDerivedType(typeof(RednoZaposleni), typeDiscriminator: "zaposleni")]
    public abstract class Oseba { 
        public string Ime { get; set; }
        public string Priimek { get; set; }
        public abstract string Mail { get;} 
        public abstract bool JeStudent { get;}
        public abstract void IzpisiPodatke();
        protected Oseba(string ime, string priimek) 
        {
            Ime = ime;
            Priimek = priimek; 
        }
    }
    public class Student : Oseba { 
        public override bool JeStudent => true;
        public Student(string ime, string priimek, Oseba vodja): base (ime, priimek) {
            Vodja = vodja;
        }
        public override string Mail => $"{Ime}.{Priimek}.student@inventura.com";
        public override void IzpisiPodatke()
        {
            Console.Write($"Oseba: {Ime} {Priimek}, {Mail} je Študent ");
            Console.Write($"--> Vodja je ");
            Vodja.IzpisiPodatke();

        }
        public Oseba Vodja { get; set; }

    }
    public class RednoZaposleni : Oseba {
        public override bool JeStudent => false;
        public override string Mail => $"{Ime}.{Priimek}@inventura.com";
        public RednoZaposleni(string ime, string priimek) : base(ime, priimek) { }
        public override void IzpisiPodatke()
        {
            Console.WriteLine($"Oseba: {Ime} {Priimek}, {Mail} ni študent");
        }
    }

    public interface IMaZaslon
    {
        int VelikostZaslona { get; set; }
    }
    public interface IMaRacKomponente
    {
        int RamGB { get; set; }
        int PomnilnikGB { get; set; }
        string PridobiSpecifikacije();
    }

    [JsonDerivedType(typeof(Prenosnik), typeDiscriminator: "prenosnik")]
    [JsonDerivedType(typeof(Zaslon), typeDiscriminator: "zaslon")]
    [JsonDerivedType(typeof(Stacionarniracunalnik), typeDiscriminator: "stacionarni")]
    public abstract class Sredstvo
    {
        public string InventarnaStevilka { get; set; }
        public string Proizvajalec { get; set; }
        public Oseba Lastnik { get; set; }

        public string Model { get; set; }
        public bool JeDodeljeno { get; set; } = false;
        protected Sredstvo(string inventarnaStevilka, string model, string proizvajalec)
        {
            if (string.IsNullOrEmpty(inventarnaStevilka)) throw new Exception("Moras vnesti inventarno stevilko");

            this.InventarnaStevilka = inventarnaStevilka;
            this.Model = model;
            this.Proizvajalec = proizvajalec;
           // Console.WriteLine("Skupni del sredstva je nastavljen.");
            Proizvajalec = proizvajalec;
        }
        public abstract string PridobiOpis(); // lahko tut virtual, samo virtual bi morali ze tukaj definirati
    }
    public class Prenosnik : Sredstvo, IMaZaslon, IMaRacKomponente
    {
        public int VelikostZaslona { get; set; }
        public int RamGB { get; set; }
        public int PomnilnikGB { get; set; }
        public Prenosnik(string inventarnaStevilka, string model, string proizvajalec, int VelikostZaslona, int RamGB, int PomnilnikGB) : base(inventarnaStevilka, model, proizvajalec)
        {
            this.VelikostZaslona = VelikostZaslona;
            this.RamGB = RamGB;
            this.PomnilnikGB = PomnilnikGB;
           // Console.WriteLine("2. Specifični del prenosnika nastavljen.");
        }
        public string PridobiSpecifikacije() => $"{RamGB}GB RAM, Shranjevanje: {PomnilnikGB}GB";
        public override string PridobiOpis() => $"Prenosnik {Proizvajalec} {Model} {VelikostZaslona} [{InventarnaStevilka}] {(JeDodeljeno ? "je dodeljen" : "ni dodeljen")}";
    }
    public class Stacionarniracunalnik : Sredstvo, IMaRacKomponente
    {
        public int RamGB { get; set; }
        public int PomnilnikGB { get; set; }
        public Stacionarniracunalnik(string inventarnaStevilka, string model, string proizvajalec, int RamGB, int PomnilnikGB) : base(inventarnaStevilka, model, proizvajalec){
            this.RamGB= RamGB;
            this.PomnilnikGB= PomnilnikGB;
        }

        public string PridobiSpecifikacije() => $"{RamGB}GB RAM, Shranjevanje: {PomnilnikGB}GB";
        public override string PridobiOpis() => $"Stacionarni računalnik {Proizvajalec} {Model} [{InventarnaStevilka}] {(JeDodeljeno ? "je dodeljen" : "ni dodeljen")}";
    }
    public class Zaslon : Sredstvo, IMaZaslon
    {
        public int VelikostZaslona { get; set; }
        public Zaslon(string inventarnaStevilka, string model, string proizvajalec, int VelikostZaslona) : base(inventarnaStevilka, model, proizvajalec)
        {
            this.VelikostZaslona = VelikostZaslona;
           // Console.WriteLine("2. Specifični del zaslona nastavljen.");
        }
        public override string PridobiOpis() => $"Zaslon {Proizvajalec} {Model} {VelikostZaslona} [{InventarnaStevilka}] {(JeDodeljeno ? "je dodeljen" : "ni dodeljen")}";
    }
    public static class SredstvoFactory
    {
        public static Sredstvo Kreiraj(string vrstaSredstva, string inv, string mod, string pro, int vel = 0, int ram = 0, int pom = 0)
        {
            return vrstaSredstva.ToLower() switch
            {
                "prenosnik" => new Prenosnik(inv, mod, pro, vel, ram, pom),
                "zaslon" => new Zaslon(inv, mod, pro, vel),
                "stacionarni" => new Stacionarniracunalnik(inv, mod, pro, ram, pom),
                _ => throw new ArgumentException("Neznan tip opreme!")
            };
        }
    }
    internal class Program
    {
        public static void IzpisiMeni() {
            Console.WriteLine("");
            Console.WriteLine("------ INVENTURA APP ------");
            Console.WriteLine("Izberi opcijo iz spodnjega zbirnega menija");
            Console.WriteLine("(1) Izpis vseh uporabnikov");
            Console.WriteLine("(2) Dodajanje uporabnika");
            Console.WriteLine("(3) Brisanje euporabnika");
            Console.WriteLine("(4) Urejanje uporabnika");
            Console.WriteLine("(5) Izpis proste opreme");
            Console.WriteLine("(6) Izpis opreme uporabnika");
            Console.WriteLine("(7) Dodelitev opreme uporabniku");
            Console.WriteLine("(8) Dodajanje opreme");
            Console.WriteLine("(9) Izpis vse opreme");
            Console.WriteLine("(10) Izhod iz aplikacije");
            Console.WriteLine("");

        }
        static async Task Main(string[] args)
        {
            await Inventar.Instance.NaloziPodatkeAsync();
            while (true)
            {

                IzpisiMeni();
                Console.WriteLine("Vnesi ukaz: ");
                var ukaz = Console.ReadLine();
                
                // Prva preveri ali je vnesena stevilka in shrani v spr. izbra, druga pa preveri ce obstaja ta vr. v enumeraciji
                if (Enum.TryParse(ukaz, out IzbirniMeni izbira) && Enum.IsDefined(typeof(IzbirniMeni), izbira))
                {
                    //Console.WriteLine($"Izbrali ste ukaz {ukaz}");
                    switch (izbira) {
                        case IzbirniMeni.IzpisUporabnikov:
                            /*Console.WriteLine("Izpis vseh uporabnikov:");
                            RednoZaposleni re = new RednoZaposleni("Jon", "Breskvar");
                            Student st = new Student("Luka", "Osredkar", re);
                            re.IzpisiPodatke();
                            st.IzpisiPodatke();
                            */
                            Inventar.Instance.IzpisiVseOsebe();
                            break;
                        case IzbirniMeni.IzpisProsteOpreme:
                            /* Console.WriteLine("Izpis proste opreme:");
                             Prenosnik p = new Prenosnik("20057898", "ProBook", "HP", 17, 8, 256);
                             Zaslon z = new Zaslon("20059999", "Stellar", "Dell", 27);
                             Stacionarniracunalnik s = new Stacionarniracunalnik("20034848", "Tower-G8", "HP", 8, 512);
                             Console.WriteLine(p.PridobiOpis());
                             Console.WriteLine(z.PridobiOpis());
                             Console.WriteLine(s.PridobiOpis());
                            */
                            Inventar.Instance.IzpisiNedodeljeno();
                            break;
                        case IzbirniMeni.DodajanjeOpreme:
                            Inventar.Instance.UstvariSredstvo();
                            await Inventar.Instance.ShraniPodatkeAsync();
                            break;
                        case IzbirniMeni.DodajanjeUporabnika:
                            Inventar.Instance.DodajOsebo();
                            await Inventar.Instance.ShraniPodatkeAsync();
                            break;
                        case IzbirniMeni.IzpisVseOpreme:
                            Inventar.Instance.IzpisiVsoOpremo();
                            break;
                        case IzbirniMeni.DodelitevOpreme:
                            Inventar.Instance.DodeliSredstvoOsebi();
                            await Inventar.Instance.ShraniPodatkeAsync();
                            break;
                        case IzbirniMeni.IzpisOpremeUporabnika:
                            Inventar.Instance.IzpisiOpremoOsebe();
                            break;
                        case IzbirniMeni.Izhod:
                            Environment.Exit(0);
                            break;
                        case IzbirniMeni.BrisanjeUporabnika:
                            Inventar.Instance.IzbrisiOsebo();
                            await Inventar.Instance.ShraniPodatkeAsync();
                            break;
                        default:
                            Console.WriteLine("Funkcija ni implementirana");
                            break;
                    }
                }
                else
                {
                    Console.WriteLine("Napaka: ukaz ne obstaja!");
                }
                


            }
        }
    }
}
