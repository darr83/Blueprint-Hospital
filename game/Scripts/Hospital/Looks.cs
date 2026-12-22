using System;
using BlueprintHospital.Simulation.Medical;
using BlueprintHospital.Simulation.Patients;
using BlueprintHospital.Simulation.Staff;
using BlueprintHospital.Simulation.Transport;
using Godot;

namespace BlueprintHospital.Hospital;

/// <summary>
/// Uniforms and appearances. Every person is drawn the same way by <see cref="Figures"/> from a
/// <see cref="PersonLook"/>; this class decides what each one looks like.
/// <para>
/// Staff follow common UK hospital practice, and every job has its own clear uniform: a colour, a
/// trim and one or two pieces of kit. Nurses wear tunics that darken with seniority (sky blue,
/// royal blue, navy with red piping, then charcoal with red epaulettes); doctors wear teal scrubs
/// that darken from junior doctor to registrar, and consultants a shirt and tie; theatre staff
/// wear caps and masks. Everyone clinical is bare below the elbows. When a new staff role is
/// added, give it a look here in the same way: its own colour and trim that no other role uses.
/// </para>
/// <para>
/// Patients and visitors are made from their id, sex and age, so each keeps one face, hair style
/// and outfit, children are child-sized and the elderly look their age.
/// </para>
/// </summary>
public static class Looks
{
    public static readonly Color Red = new("#E53935");
    public static readonly Color Amber = new("#F9A825");
    public static readonly Color Green = new("#43A047");

    private static readonly Color[] SkinTones =
    {
        new("#F5D3BC"), new("#F1C7A5"), new("#E0AC86"), new("#C68C5F"), new("#9C6B43"), new("#6E4A2E"),
    };

    private static readonly Color HairBlack = new("#1E1A18");
    private static readonly Color HairDark = new("#2B1E16");
    private static readonly Color HairBrown = new("#4A3020");
    private static readonly Color HairChestnut = new("#6B3A22");
    private static readonly Color HairLight = new("#8A5A33");
    private static readonly Color HairBlonde = new("#C9A15A");
    private static readonly Color HairGinger = new("#B5562A");
    private static readonly Color HairGrey = new("#9A9A9A");
    private static readonly Color HairSilver = new("#B8B8B8");
    private static readonly Color HairWhite = new("#D9D9D6");

    private static readonly Color[] TopColours =
    {
        new("#3E5C76"), new("#7A3B47"), new("#4D6B3C"), new("#8A6E2F"), new("#55476E"), new("#2F4F4F"), new("#C2571A"), new("#B5525C"),
        new("#7FB6A4"), new("#D9A441"), new("#4A4A52"), new("#3F6F8F"), new("#9C8AD0"), new("#E88AB0"), new("#6E2F3A"), new("#F2F4F7"),
    };

    private static readonly Color[] TrouserColours =
    {
        new("#2F3E57"), new("#3B3B3B"), new("#5B5048"), new("#24324A"), new("#6B6B6B"), new("#22262B"), new("#8A7F72"),
    };

    private static readonly Color[] JeansColours = { new("#2F3E57"), new("#6C8CB5"), new("#3F5F8A"), new("#24324A") };

    private static readonly Color[] ShirtColours =
    {
        new("#BFD7EE"), new("#F2F4F7"), new("#D8CDE8"), new("#F3D9DC"), new("#CFE3D4"),
    };

    private static readonly Color[] CapColours =
    {
        new("#1D3A6E"), new("#7A2E4A"), new("#2F7D6B"), new("#5A3D7A"), new("#C2571A"), new("#3B7DD8"),
    };

    private static readonly Color[] CoatColours =
    {
        new("#2F3E57"), new("#5B4636"), new("#3F5240"), new("#6E2F3A"), new("#4A4A52"), new("#8A6E4B"),
    };

    private static readonly Color[] ScarfColours = { new("#2F7D6B"), new("#1D3A6E"), new("#7A2E4A"), new("#55476E"), new("#B5525C"), new("#3B3B3B") };

    private static readonly Color[] FrameColours = { new("#2B2F33"), new("#7A2E4A"), new("#8A6A45"), new("#1D3A6E") };

    private static readonly Color[] BrightColours = { new("#F2C230"), new("#E0559A"), new("#3B7DD8"), new("#D03A3A"), new("#43A047") };

    private static readonly Color[] ShoeColours = { new("#2B2F33"), new("#3A2A1E"), new("#E8ECEF"), new("#5A3B22"), new("#3B7DD8"), new("#B5525C") };

    /// <summary>A repeatable roll for one person: the same id and question always give the same answer.</summary>
    private static int Roll(int seed, int question, int sides)
    {
        unchecked
        {
            var h = (uint)((seed * 73856093) ^ (question * 19349663) ^ 0x5bd1e995);
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            h *= 3266489917u;
            h ^= h >> 16;
            return (int)(h % (uint)sides);
        }
    }

    private static T Pick<T>(int seed, int question, params T[] options) => options[Roll(seed, question, options.Length)];

    /// <summary>Hair colour: it follows skin tone loosely, and greys then whitens with age.</summary>
    private static Color HairColour(int seed, int skin, int age)
    {
        if (age >= 75)
        {
            return Pick(seed, 20, HairWhite, HairSilver, HairWhite, HairGrey);
        }

        if (age >= 58 && Roll(seed, 21, 4) != 0)
        {
            return Pick(seed, 20, HairGrey, HairSilver, HairGrey);
        }

        return skin >= 3
            ? Pick(seed, 22, HairBlack, HairDark, HairBlack, HairBrown)
            : Pick(seed, 22, HairDark, HairBrown, HairChestnut, HairLight, HairBlonde, HairGinger, HairBlack, HairBrown);
    }

    private static StaffLook Person(int seed, bool female, int age)
    {
        var skin = Roll(seed, 1, SkinTones.Length);
        return new StaffLook(seed, female, age, skin, SkinTones[skin], HairColour(seed, skin, age));
    }

    private readonly record struct StaffLook(int Seed, bool Female, int Age, int SkinIndex, Color Skin, Color Hair);

    /// <summary>The face everyone is born with: glasses, facial hair, freckles and laughter lines, by age and sex.</summary>
    private static PersonLook WithFace(PersonLook look, int seed, bool female, int age, int skin, bool neat)
    {
        var glasses = age >= 70 ? Roll(seed, 30, 3) != 0 : age >= 50 ? Roll(seed, 30, 2) == 0 : age >= 18 ? Roll(seed, 30, 5) == 0 : Roll(seed, 30, 9) == 0;
        var man = !female && age >= 20;
        var hair = man ? Roll(seed, 31, 10) : -1;
        var turban = look.Style == HairStyle.Turban;
        return look with
        {
            Female = female,
            Glasses = glasses,
            GlassesFrame = FrameColours[Roll(seed, 32, FrameColours.Length)],
            Beard = turban || hair is 0 or 1,
            Stubble = !turban && hair is 2 or 3 && !neat,
            Moustache = !turban && hair == 4 && age >= 38,
            Freckles = skin <= 1 && age < 32 && Roll(seed, 33, 4) == 0,
            Blush = age < 12,
            Wrinkles = age >= 62,
            Lips = female && age >= 17 && Roll(seed, 34, 2) == 0 ? Pick(seed, 35, new Color("#B5525C"), new Color("#A8455A"), new Color("#C2574A")) : null,
            Mouth = age < 12 ? Pick(seed, 36, Mouth.Grin, Mouth.Smile, Mouth.Flat) : Pick(seed, 36, Mouth.Smile, Mouth.Smile, Mouth.Flat, Mouth.Smile),
        };
    }

    /// <summary>A staff member's hair: long hair is tied back or covered (hair off the collar).</summary>
    private static HairStyle StaffHair(int seed, bool female, int age) => female
        ? Roll(seed, 10, 14) == 0 ? HairStyle.Hijab
            : age >= 55 ? Pick(seed, 11, HairStyle.Bob, HairStyle.Bun, HairStyle.Short, HairStyle.Perm)
            : Pick(seed, 11, HairStyle.Bun, HairStyle.Ponytail, HairStyle.Bob, HairStyle.Braids, HairStyle.Short, HairStyle.SidePart, HairStyle.Ponytail, HairStyle.Curly)
        : Roll(seed, 10, 18) == 0 ? HairStyle.Turban
            : age >= 52 ? Pick(seed, 11, HairStyle.Balding, HairStyle.Receding, HairStyle.Bald, HairStyle.Short, HairStyle.SidePart)
            : Pick(seed, 11, HairStyle.Short, HairStyle.Crop, HairStyle.SidePart, HairStyle.Quiff, HairStyle.Curly, HairStyle.Short, HairStyle.Receding);

    /// <summary>A mental health nurse's polo: navy trousers, a personal alarm, keys on the belt and a lanyard.</summary>
    private static PersonLook MentalHealthPolo(string colour, string? collar, StaffLook who, Color hair) =>
        new(new Color(colour), new Color("#1E2A3A"), who.Skin, hair)
        {
            Kind = TopKind.Polo, Trim = collar is null ? null : new Color(collar), Lanyard = true, Alarm = true, Keys = true, ShoeColour = new Color("#1C1F22"),
        };

    public static PersonLook Staff(StaffMember member)
    {
        var seed = member.Id;
        var age = member.Age > 0 ? member.Age : 25 + Roll(seed, 2, 35);

        // Nursing and midwifery are mostly women; the other roles are an even mix.
        var female = member.Role switch
        {
            StaffRole.Midwife => Roll(seed, 3, 10) != 0,
            StaffRole.Nurse or StaffRole.OutreachNurse or StaffRole.HealthcareAssistant or StaffRole.ScrubNurse or StaffRole.Receptionist or StaffRole.ChildrensNurse => Roll(seed, 3, 10) < 7,
            StaffRole.MentalHealthNurse or StaffRole.SupportWorker => Roll(seed, 3, 10) < 6,
            StaffRole.Porter => Roll(seed, 3, 10) < 3,
            _ => Roll(seed, 3, 2) == 0,
        };
        var who = Person(seed, female, age);
        var style = StaffHair(seed, female, age);
        var hair = style is HairStyle.Hijab or HairStyle.Turban ? ScarfColours[Roll(seed, 12, ScarfColours.Length)] : who.Hair;
        var cap = CapColours[Roll(seed, 13, CapColours.Length)];
        var grade = member.Grade;
        bool Is(string text) => grade.Contains(text, StringComparison.OrdinalIgnoreCase);

        PersonLook Tunic(string colour, string piping, string trousers) =>
            new(new Color(colour), new Color(trousers), who.Skin, hair) { Kind = TopKind.Tunic, Trim = new Color(piping), Lanyard = true };
        PersonLook Scrubs(string colour) =>
            new(new Color(colour), new Color(colour).Darkened(0.1f), who.Skin, hair) { Kind = TopKind.Scrubs, Lanyard = true };

        var look = member.Role switch
        {
            // Doctors: teal scrubs that darken with seniority; consultants wear a shirt and tie.
            StaffRole.Doctor when Is("Consultant") => new PersonLook(ShirtColours[Roll(seed, 14, ShirtColours.Length)], new Color("#2E3440"), who.Skin, hair)
            {
                Kind = TopKind.Shirt, Tie = Pick(seed, 15, new Color("#8E2448"), new Color("#1D3A6E"), new Color("#2F7D6B")), Stethoscope = true, Lanyard = true, ShoeColour = new Color("#3A2A1E"),
            },
            StaffRole.Doctor when Is("Registrar") => Scrubs("#1C5568") with { Stethoscope = true, Pocket = true },
            StaffRole.Doctor when Is("Junior") => Scrubs("#63C2B4") with { Stethoscope = true, Pocket = true },
            StaffRole.Doctor => Scrubs("#1F8A8A") with { Stethoscope = true, Pocket = true },

            // Nurses: the tunic darkens with the band.
            StaffRole.Nurse when Is("Band 8") || Is("Band 9") || Is("Matron") => Tunic("#2A2E36", "#E04848", "#1C1F26") with { FobWatch = true, Epaulettes = new Color("#E04848") },
            StaffRole.Nurse when Is("Band 7") || Is("Senior") || Is("Sister") => Tunic("#1D3A6E", "#E04848", "#18233A") with { FobWatch = true, Pocket = true },
            StaffRole.Nurse when Is("Band 6") => Tunic("#2F6FD0", "#FFFFFF", "#1B2C4A") with { FobWatch = true, Pocket = true },
            StaffRole.Nurse => Tunic("#6FB1E8", "#FFFFFF", "#1B2C4A") with { FobWatch = true, Pocket = true },
            StaffRole.OutreachNurse => Tunic("#1D3A6E", "#F2B134", "#18233A") with { FobWatch = true, Stethoscope = true, Epaulettes = new Color("#F2B134") },
            StaffRole.HealthcareAssistant => Tunic("#A9C7B8", "#FFFFFF", "#2B3440") with { FobWatch = true, Gloves = new Color("#8FC3E6") },

            // Midwives wear plum; senior and consultant midwives a deep aubergine with epaulettes.
            StaffRole.Midwife when Is("Band 7") || Is("Band 8") => Tunic("#4A1F55", "#E7C6E0", "#24182B") with { FobWatch = true, Epaulettes = new Color("#E7C6E0") },
            StaffRole.Midwife => Tunic("#A23B86", "#F2D5EC", "#2A1E33") with { FobWatch = true, Pocket = true },

            // Children's nurses: a coral tunic that deepens with the band; the matron's has gold epaulettes.
            StaffRole.ChildrensNurse when Is("Band 8") || Is("Matron") => Tunic("#7E2E2A", "#F2C230", "#201A1E") with { FobWatch = true, Epaulettes = new Color("#F2C230") },
            StaffRole.ChildrensNurse when Is("Band 7") || Is("Sister") => Tunic("#B8483E", "#FFFFFF", "#24202A") with { FobWatch = true, Pocket = true },
            StaffRole.ChildrensNurse when Is("Band 6") => Tunic("#EF7D62", "#F2C230", "#2A2E3A") with { FobWatch = true, Pocket = true },
            StaffRole.ChildrensNurse => Tunic("#EF7D62", "#FFFFFF", "#2A2E3A") with { FobWatch = true, Pocket = true },

            // Paediatric doctors: periwinkle scrubs that darken with seniority; consultants a cream shirt and a bow tie.
            StaffRole.Paediatrician when Is("Consultant") => new PersonLook(new Color("#F4F1E6"), new Color("#3A3F4A"), who.Skin, hair)
            {
                Kind = TopKind.Shirt, BowTie = Pick(seed, 15, new Color("#2F6FD0"), new Color("#D03A3A"), new Color("#2E7D4F")), Stethoscope = true, Lanyard = true, ShoeColour = new Color("#3A2A1E"),
            },
            StaffRole.Paediatrician when Is("Registrar") => Scrubs("#4C5BC0") with { Stethoscope = true, Pocket = true },
            StaffRole.Paediatrician when Is("Junior") => Scrubs("#9AA6EA") with { Stethoscope = true, Pocket = true },
            StaffRole.Paediatrician => Scrubs("#6C79D2") with { Stethoscope = true, Pocket = true },

            // Play specialists: a bright green tee with a yellow star and a rainbow lanyard; the senior's is darker.
            StaffRole.PlaySpecialist => new PersonLook(new Color(Is("Band 5") ? "#2E7D32" : "#43A047"), new Color("#2B3A55"), who.Skin, hair)
            {
                Kind = TopKind.Tee, Motif = new Color("#FFD54F"), Lanyard = true, LanyardColour = new Color("#E8408A"), ShoeColour = new Color("#F2F4F7"),
            },

            // Mental health nurses: no tunic or stethoscope, a teal polo that deepens with the band, with a
            // personal alarm and keys on the belt. Band 6 liaison nurses have an amber collar.
            StaffRole.MentalHealthNurse when Is("Band 8") || Is("Matron") => MentalHealthPolo("#004F59", null, who, hair) with { Epaulettes = new Color("#8FD9E4") },
            StaffRole.MentalHealthNurse when Is("Band 7") || Is("Manager") => MentalHealthPolo("#00707E", null, who, hair),
            StaffRole.MentalHealthNurse when Is("Band 6") => MentalHealthPolo("#00ACC1", "#F2B134", who, hair),
            StaffRole.MentalHealthNurse => MentalHealthPolo("#8FD9E4", null, who, hair),

            // Support workers: a lilac polo with the same alarm and keys; the senior support worker's is a shade deeper.
            StaffRole.SupportWorker when Is("Senior") => MentalHealthPolo("#9C8DD0", null, who, hair),
            StaffRole.SupportWorker => MentalHealthPolo("#B7ABDF", null, who, hair),

            // Psychiatrists: smart casual, no tie, no white coat, no stethoscope; consultants in a blazer.
            StaffRole.Psychiatrist when Is("Consultant") => new PersonLook(new Color("#EEF2F5"), new Color("#30343C"), who.Skin, hair)
            {
                Kind = TopKind.Shirt, Jacket = Pick(seed, 15, new Color("#2B3A55"), new Color("#4A4F57"), new Color("#5B4636")), Lanyard = true, Alarm = true, ShoeColour = new Color("#3A2A1E"),
            },
            StaffRole.Psychiatrist when Is("Registrar") || Is("Specialty") => new PersonLook(Pick(seed, 14, new Color("#6E8FAF"), new Color("#7B6E9C"), new Color("#5E8C7A")), new Color("#2E3440"), who.Skin, hair)
            {
                Kind = TopKind.Jumper, Trim = new Color("#F2F4F7"), Lanyard = true, Alarm = true, ShoeColour = new Color("#3A2A1E"),
            },
            StaffRole.Psychiatrist => new PersonLook(ShirtColours[Roll(seed, 14, ShirtColours.Length)], new Color("#3A3F4A"), who.Skin, hair)
            {
                Kind = TopKind.Shirt, Lanyard = true, Alarm = true, ShoeColour = new Color("#2A2A2E"),
            },

            // Occupational therapists: a white tunic with bottle-green piping and trousers, with the mental health alarm and keys.
            StaffRole.OccupationalTherapist when Is("Band 7") => Tunic("#FFFFFF", "#1F6B45", "#1F6B45") with { Alarm = true, Keys = true, Epaulettes = new Color("#1F6B45") },
            StaffRole.OccupationalTherapist => Tunic("#FFFFFF", "#1F6B45", "#1F6B45") with { Alarm = true, Keys = true },

            // Psychologists: smart casual in a mustard jumper (the consultant in a cardigan over a shirt), lanyard and alarm.
            StaffRole.Psychologist when Is("Consultant") => new PersonLook(new Color("#B8860B"), new Color("#2E3440"), who.Skin, hair)
            {
                Kind = TopKind.Cardigan, Trim = new Color("#F2F4F7"), Lanyard = true, Alarm = true, ShoeColour = new Color("#3A2A1E"),
            },
            StaffRole.Psychologist => new PersonLook(new Color(Is("Assistant") ? "#E3B23C" : "#D4A017"), new Color("#2E3440"), who.Skin, hair)
            {
                Kind = TopKind.Jumper, Trim = new Color("#F2F4F7"), Lanyard = true, Alarm = true, ShoeColour = new Color("#3A2A1E"),
            },

            // Theatre and procedure staff: scrubs, a cap and a mask.
            StaffRole.Surgeon => Scrubs("#4E9C6F") with { Cap = new Color("#3E7F5A"), Mask = true, Lanyard = false, ShoeColour = new Color("#E8ECEF") },
            StaffRole.Anaesthetist => Scrubs("#3F5FA8") with { Cap = cap, Mask = true, Stethoscope = true, ShoeColour = new Color("#2F6FD0") },
            // Scrub nurses: plum theatre scrubs, a patterned cap, mask and blue gloves; the theatre sister's are darker with a fob watch.
            StaffRole.ScrubNurse when Is("Band 7") => Scrubs("#4A2445") with { Cap = cap, Mask = true, Gloves = new Color("#8FC3E6"), FobWatch = true, ShoeColour = new Color("#E8ECEF") },
            StaffRole.ScrubNurse => Scrubs("#8C4A7E") with { Cap = cap, Mask = true, Gloves = new Color("#8FC3E6"), ShoeColour = new Color("#E8ECEF") },
            StaffRole.Endoscopist => Scrubs("#5A4E9C") with { Cap = new Color("#5A4E9C"), Apron = new Color("#DDEBF2") },

            // Diagnostics and therapy.
            StaffRole.Radiographer => Tunic("#F2F5F7", "#8E2448", "#8E2448") with { Badge = new Color("#F2C230") },
            StaffRole.Sonographer => Tunic("#2F5D73", "#9ED0E6", "#1E2E3A"),
            StaffRole.CardiacPhysiologist => Tunic("#C8453F", "#FFFFFF", "#2B2F3A"),
            StaffRole.Neurophysiologist => Tunic("#7A5AA8", "#FFFFFF", "#2B2F3A"),
            StaffRole.Pharmacist => Tunic("#2E7D4F", "#FFFFFF", "#2B3440") with { Pocket = true },
            StaffRole.PlasterTechnician => Tunic("#5D6B78", "#FFFFFF", "#2B3440") with { Apron = new Color("#E9E4D6") },
            StaffRole.Physiotherapist => new PersonLook(Colors.White, new Color("#1A3A5C"), who.Skin, hair)
            {
                Kind = TopKind.Polo, Epaulettes = new Color("#1A3A5C"), Lanyard = true, ShoeColour = new Color("#F2F4F7"),
            },

            // Porters: a yellow polo with reflective bands and a radio on the belt.
            StaffRole.Porter => new PersonLook(new Color("#E0B020"), new Color("#22262B"), who.Skin, hair)
            {
                Kind = TopKind.Polo, HiVis = true, Radio = true, Lanyard = true, ShoeColour = new Color("#1C1F22"),
            },

            // Cleaners: a navy polo under a green tabard, with yellow rubber gloves.
            StaffRole.Cleaner => new PersonLook(new Color("#26375E"), new Color("#22262B"), who.Skin, hair)
            {
                Kind = TopKind.Polo, Apron = new Color("#6FAE3A"), Gloves = new Color("#F2C230"), Lanyard = true, ShoeColour = new Color("#1C1F22"),
            },

            // PALS: smart office clothes, a teal blazer over a white shirt with a big PALS badge; the manager's blazer is charcoal.
            StaffRole.PalsOfficer => new PersonLook(Colors.White, new Color("#2E3440"), who.Skin, hair)
            {
                Kind = TopKind.Shirt, Jacket = new Color(Is("Band 6") ? "#3A4150" : "#0E7C86"), Badge = new Color("#F2C230"), Lanyard = true, LanyardColour = new Color("#0E7C86"), ShoeColour = new Color("#2A1E16"),
            },

            // Reception: a lilac blazer over a blouse.
            _ => new PersonLook(new Color("#F3F0FA"), new Color("#2E2E38"), who.Skin, hair)
            {
                Kind = TopKind.Shirt, Jacket = new Color("#7C6AA8"), Lanyard = true,
            },
        };

        look = look with { Style = style, Bobble = new Color("#F2C230"), Build = 0.92f + (Roll(seed, 4, 5) * 0.06f) };
        return WithFace(look, seed, female, age, who.SkinIndex, neat: true);
    }

    /// <summary>
    /// An ambulance crew member: the green paramedic uniform with reflective trim, epaulettes and a radio.
    /// <paramref name="seed"/> picks the face and hair, so each crew looks the same every time it is drawn.
    /// </summary>
    public static PersonLook Paramedic(int seed)
    {
        var female = Roll(seed, 3, 2) == 0;
        var age = 24 + Roll(seed, 2, 30);
        var who = Person(seed, female, age);
        var style = StaffHair(seed, female, age);
        var hair = style is HairStyle.Hijab or HairStyle.Turban ? ScarfColours[Roll(seed, 12, ScarfColours.Length)] : who.Hair;
        var look = new PersonLook(new Color("#1F5A3E"), new Color("#173A2A"), who.Skin, hair)
        {
            Kind = TopKind.Tunic, Trim = new Color("#C9D6D0"), Epaulettes = new Color("#C9D6D0"), Radio = true, ShoeColour = new Color("#1A1C1E"),
            Style = style, Build = 0.95f + (Roll(seed, 4, 5) * 0.06f),
        };
        return WithFace(look, seed, female, age, who.SkinIndex, neat: true);
    }

    /// <summary>The colour that stands for a staff member's uniform in lists and on route lines.</summary>
    public static Color UniformColour(StaffMember member) => Staff(member).Jacket ?? Staff(member).Top;

    /// <summary>A member of the public in their own clothes, from who they are.</summary>
    private static PersonLook Civilian(int seed, Sex sex, int age, bool coat, bool bump)
    {
        var female = sex == Sex.Female;
        var who = Person(seed, female, age);
        var toddler = age < 5;
        var child = age < 12;
        var teen = age is >= 12 and < 18;
        var old = age >= 70;
        var top = TopColours[Roll(seed, 5, TopColours.Length)];
        var bright = BrightColours[Roll(seed, 6, BrightColours.Length)];

        HairStyle style;
        if (child)
        {
            style = female
                ? Pick(seed, 10, HairStyle.Pigtails, HairStyle.Ponytail, HairStyle.Bob, HairStyle.Braids, HairStyle.Curly, HairStyle.Long)
                : Pick(seed, 10, HairStyle.Short, HairStyle.Crop, HairStyle.Curly, HairStyle.SidePart, HairStyle.Short);
        }
        else if (old)
        {
            style = female
                ? Pick(seed, 10, HairStyle.Perm, HairStyle.Bun, HairStyle.Bob, HairStyle.Short, HairStyle.Perm)
                : Pick(seed, 10, HairStyle.Balding, HairStyle.Bald, HairStyle.Receding, HairStyle.Short, HairStyle.Balding);
        }
        else if (female)
        {
            style = !teen && Roll(seed, 9, 12) == 0
                ? HairStyle.Hijab
                : Pick(seed, 10, HairStyle.Long, HairStyle.Wavy, HairStyle.Bob, HairStyle.Ponytail, HairStyle.Bun, HairStyle.Braids, HairStyle.Curly, HairStyle.Short, HairStyle.SidePart, who.SkinIndex >= 3 ? HairStyle.Afro : HairStyle.Long);
        }
        else
        {
            style = age >= 25 && Roll(seed, 9, 20) == 0 ? HairStyle.Turban
                : age >= 48 ? Pick(seed, 10, HairStyle.Receding, HairStyle.Balding, HairStyle.Bald, HairStyle.Short, HairStyle.SidePart, HairStyle.Crop)
                : Pick(seed, 10, HairStyle.Short, HairStyle.Crop, HairStyle.SidePart, HairStyle.Quiff, HairStyle.Curly, HairStyle.Short, age >= 32 ? HairStyle.Receding : HairStyle.Quiff, who.SkinIndex >= 3 ? HairStyle.Afro : HairStyle.Short);
        }

        // Clothes suit their age: dungarees and bright T-shirts on small children, hoodies on
        // teenagers, cardigans on the elderly.
        TopKind kind;
        if (toddler)
        {
            kind = Pick(seed, 40, TopKind.Dungarees, TopKind.Stripes, TopKind.Tee, TopKind.Dungarees);
        }
        else if (child)
        {
            kind = female ? Pick(seed, 40, TopKind.Tee, TopKind.Dress, TopKind.Stripes, TopKind.Hoodie, TopKind.Jumper) : Pick(seed, 40, TopKind.Tee, TopKind.Stripes, TopKind.Hoodie, TopKind.Jumper, TopKind.Stripes);
        }
        else if (teen)
        {
            kind = Pick(seed, 40, TopKind.Hoodie, TopKind.Tee, TopKind.Jumper, TopKind.Stripes, TopKind.Hoodie);
        }
        else if (old)
        {
            kind = female ? Pick(seed, 40, TopKind.Cardigan, TopKind.Dress, TopKind.Jumper, TopKind.Cardigan) : Pick(seed, 40, TopKind.Cardigan, TopKind.Jumper, TopKind.Shirt, TopKind.Cardigan);
        }
        else if (female)
        {
            kind = style == HairStyle.Hijab ? Pick(seed, 40, TopKind.Jumper, TopKind.Cardigan, TopKind.Shirt)
                : Pick(seed, 40, TopKind.Tee, TopKind.Dress, TopKind.Jumper, TopKind.Cardigan, TopKind.Shirt, TopKind.Stripes, TopKind.Hoodie, TopKind.Dress);
        }
        else
        {
            kind = Pick(seed, 40, TopKind.Tee, TopKind.Shirt, TopKind.Polo, TopKind.Jumper, TopKind.Hoodie, TopKind.Stripes, TopKind.Tee, TopKind.Shirt);
        }

        if (bump && kind is TopKind.Hoodie or TopKind.Cardigan or TopKind.Shirt)
        {
            kind = TopKind.Jumper;
        }

        // Dressed for the weather: jumpers in the cold, T-shirts and polo shirts in the heat.
        var climate = WeatherLook.Climate;
        if (climate == Climate.Cold && kind is TopKind.Tee or TopKind.Polo && Roll(seed, 57, 3) != 0)
        {
            kind = teen ? TopKind.Hoodie : TopKind.Jumper;
        }
        else if (climate == Climate.Hot && kind is TopKind.Jumper or TopKind.Hoodie or TopKind.Cardigan && Roll(seed, 57, 4) != 0)
        {
            kind = old && Roll(seed, 58, 2) == 0 ? TopKind.Shirt : !female && Roll(seed, 58, 2) == 0 ? TopKind.Polo : TopKind.Tee;
        }

        if (kind is TopKind.Shirt)
        {
            top = ShirtColours[Roll(seed, 41, ShirtColours.Length)];
        }

        var legs = kind == TopKind.Dress ? LegKind.Skirt
            : female && style != HairStyle.Hijab && Roll(seed, 42, 4) == 0 ? LegKind.Skirt
            : climate != Climate.Cold && (child || (!female && age < (climate == Climate.Hot ? 65 : 40))) && Roll(seed, 43, climate == Climate.Hot ? 2 : climate == Climate.Warm ? 3 : 4) == 0 ? LegKind.Shorts
            : !old && Roll(seed, 44, 2) == 0 ? LegKind.Jeans : LegKind.Trousers;
        var trousers = legs == LegKind.Jeans ? JeansColours[Roll(seed, 45, JeansColours.Length)]
            : toddler ? Pick(seed, 45, new Color("#4D7FB8"), new Color("#B5525C"), new Color("#4D6B3C"))
            : TrouserColours[Roll(seed, 45, TrouserColours.Length)];
        var light = top.Luminance > 0.6f;
        var build = child ? 1f : 0.9f + (Roll(seed, 46, 8) * 0.05f);

        var look = new PersonLook(top, trousers, who.Skin, style is HairStyle.Hijab or HairStyle.Turban ? ScarfColours[Roll(seed, 12, ScarfColours.Length)] : who.Hair)
        {
            Kind = kind,
            Trim = kind switch
            {
                TopKind.Stripes => light ? bright : new Color("#F2F4F7"),
                TopKind.Dress => Roll(seed, 47, 3) == 0 ? null : top.Lightened(0.6f),
                TopKind.Cardigan => ShirtColours[Roll(seed, 41, ShirtColours.Length)],
                _ => null,
            },
            Motif = kind == TopKind.Tee && (child || Roll(seed, 48, 4) == 0) ? (light ? bright : new Color("#FBE3A0")) : null,
            Legs = legs,
            Tights = legs == LegKind.Skirt && (old || Roll(seed, 49, 2) == 0) ? (child ? new Color("#F2F4F7") : old ? who.Skin.Darkened(0.18f) : new Color("#3B3B3B")) : null,
            ShoeColour = child ? BrightColours[Roll(seed, 50, BrightColours.Length)] : ShoeColours[Roll(seed, 50, old ? 2 : ShoeColours.Length)],
            LongSleeves = style == HairStyle.Hijab || (kind is TopKind.Shirt && climate != Climate.Hot && Roll(seed, 51, 2) == 0) || (climate == Climate.Cold && kind is not TopKind.Dress),
            Style = style,
            Bobble = bright,
            Scale = toddler ? 0.5f : child ? Mathf.Lerp(0.6f, 0.78f, (age - 5) / 6f) : teen ? Mathf.Lerp(0.84f, 0.97f, (age - 12) / 5f) : old ? 0.95f : female ? 0.97f : 1f,
            HeadScale = toddler ? 0.8f : child ? 0.88f : teen ? 0.97f : 1f,
            Build = build,
            Belly = !female && age >= 40 && build >= 1.15f,
            Stoop = age >= 72,
            Jacket = coat && climate != Climate.Hot && !bump && !child && kind is not (TopKind.Hoodie or TopKind.Cardigan or TopKind.Dress) ? CoatColours[Roll(seed, 52, CoatColours.Length)] : null,
            Stick = age >= 78 && age < 86,
            Frame = age >= 86,
            Bump = bump,
            Teddy = toddler || (age < 8 && Roll(seed, 53, 3) == 0),
        };

        return WithFace(look, seed, female, age, who.SkinIndex, neat: false);
    }

    /// <summary>A member of the public of a given age and sex, for the art review sheets.</summary>
    public static PersonLook Preview(int seed, Sex sex, int age, bool coat = false) => Civilian(seed, sex, age, coat, bump: false);

    public static PersonLook Patient(Patient patient)
    {
        var look = Civilian(
            patient.Id,
            patient.Sex,
            patient.Age,
            coat: CoatOn(patient.Id, Roll(patient.Id, 54, 3) == 0),
            bump: patient.Maternity && !patient.Delivered);

        // Sunburn shows: pink-red skin.
        return patient.Condition.Id == "sunburn" ? look with { Skin = look.Skin.Lerp(new Color("#E0604A"), 0.38f) } : look;
    }

    /// <summary>Whether someone who would usually be in a coat (or not) has one on, given the weather: most people do in the cold.</summary>
    private static bool CoatOn(int seed, bool usual) => WeatherLook.Climate switch
    {
        Climate.Cold => usual || Roll(seed, 56, 3) != 0,
        Climate.Hot or Climate.Warm => usual && Roll(seed, 56, 3) == 0,
        _ => usual,
    };

    /// <summary>A clinic patient in their own clothes, usually with a coat on (they have come from home).</summary>
    public static PersonLook Outpatient(Outpatient outpatient, Appointment? appointment)
    {
        var seed = outpatient.AppointmentId + 100_003;
        var sex = appointment?.Sex ?? Sex.Male;
        var bump = sex == Sex.Female && outpatient.ClinicId.StartsWith("antenatal", StringComparison.Ordinal) && Roll(seed, 55, 3) != 0;
        return Civilian(seed, sex, appointment?.Age ?? 40, coat: CoatOn(seed, Roll(seed, 54, 3) != 0), bump);
    }

    /// <summary>A mum or dad staying with their child: everyday clothes (a coat when they first come in), and their child's skin tone.</summary>
    public static PersonLook Parent(Parent parent, Patient? child)
    {
        switch (parent.Escort)
        {
            case EscortKind.Police:
                return PoliceOfficer(parent);
            case EscortKind.FireCrew:
                return Firefighter(parent);
            case EscortKind.AirCrew:
                return AirCrew(parent);
            case EscortKind.Amhp:
                return Amhp(parent);
        }

        var seed = parent.Id + 200_003;
        var look = Civilian(seed, parent.Sex, parent.Age, coat: parent.FoldOutBed is null && parent.Activity != ParentActivity.InParentsRoom && CoatOn(seed, Roll(seed, 54, 3) == 0), bump: false);
        return child is null ? look : look with { Skin = Patient(child).Skin };
    }

    /// <summary>
    /// An approved mental health professional (AMHP) visiting from the council: smart casual, a cardigan or jacket over a
    /// shirt, a council lanyard and a coat in the cold. No uniform, so nothing about them says "hospital".
    /// </summary>
    public static PersonLook Amhp(Parent amhp)
    {
        var seed = amhp.Id + 400_021;
        var female = amhp.Sex == Sex.Female;
        var who = Person(seed, female, amhp.Age);
        var style = StaffHair(seed, female, amhp.Age);
        var hair = style is HairStyle.Hijab or HairStyle.Turban ? ScarfColours[Roll(seed, 12, ScarfColours.Length)] : who.Hair;
        var top = Pick(seed, 14, new Color("#E9EEF3"), new Color("#F3EBDD"), new Color("#DCE8E2"));
        var look = new PersonLook(top, Pick(seed, 15, new Color("#2F3542"), new Color("#4B4F58"), new Color("#3B3A44")), who.Skin, hair)
        {
            Kind = TopKind.Shirt, Jacket = Pick(seed, 16, new Color("#6B4E71"), new Color("#2E5E6B"), new Color("#7A5A3C")), Lanyard = true,
            LongSleeves = true, ShoeColour = new Color("#2A2522"), Style = style,
        };
        return WithFace(look, seed, female, amhp.Age, who.SkinIndex, neat: true);
    }

    /// <summary>A police officer: black uniform under a fluorescent yellow vest with silver bands, a radio and a peaked cap.</summary>
    public static PersonLook PoliceOfficer(Parent officer)
    {
        var seed = officer.Id + 400_009;
        var female = officer.Sex == Sex.Female;
        var who = Person(seed, female, officer.Age);
        var style = female ? Pick(seed, 10, HairStyle.Bun, HairStyle.Ponytail, HairStyle.Bun) : Pick(seed, 10, HairStyle.Short, HairStyle.Crop, HairStyle.Short);
        var look = new PersonLook(new Color("#D4E02A"), new Color("#15181C"), who.Skin, who.Hair)
        {
            Kind = TopKind.Polo, HiVis = true, Radio = true, PoliceHat = true, Epaulettes = new Color("#15181C"),
            LongSleeves = WeatherLook.Climate != Climate.Hot, ShoeColour = new Color("#0F1113"), Style = style,
            Build = 1f + (Roll(seed, 4, 4) * 0.05f),
        };
        return WithFace(look, seed, female, officer.Age, who.SkinIndex, neat: true);
    }

    /// <summary>
    /// A firefighter: dark navy fire tunic and leggings with the bright yellow and silver bands, a radio, black
    /// boots, and a yellow helmet with its visor up.
    /// </summary>
    public static PersonLook Firefighter(Parent crew)
    {
        var seed = crew.Id + 400_013;
        var female = crew.Sex == Sex.Female;
        var who = Person(seed, female, crew.Age);
        var style = female ? Pick(seed, 10, HairStyle.Bun, HairStyle.Ponytail, HairStyle.Bun) : Pick(seed, 10, HairStyle.Short, HairStyle.Crop, HairStyle.Bald);
        var look = new PersonLook(new Color("#1E2633"), new Color("#1A212C"), who.Skin, who.Hair)
        {
            Kind = TopKind.Tunic, Trim = new Color("#E8E23A"), Epaulettes = new Color("#C7CCD1"), Radio = true, LongSleeves = true,
            ShoeColour = new Color("#0D0F12"), Style = style, FireHelmet = true, Build = 1.04f + (Roll(seed, 4, 4) * 0.05f),
        };
        return WithFace(look, seed, female, crew.Age, who.SkinIndex, neat: true);
    }

    /// <summary>The air ambulance paramedic: a red flight suit with reflective trim, a radio on the chest and black boots.</summary>
    public static PersonLook AirCrew(Parent crew)
    {
        var seed = crew.Id + 400_017;
        var female = crew.Sex == Sex.Female;
        var who = Person(seed, female, crew.Age);
        var style = StaffHair(seed, female, crew.Age);
        var hair = style is HairStyle.Hijab or HairStyle.Turban ? ScarfColours[Roll(seed, 12, ScarfColours.Length)] : who.Hair;
        var look = new PersonLook(new Color("#B3202A"), new Color("#A51D27"), who.Skin, hair)
        {
            Kind = TopKind.Tunic, Trim = new Color("#D9DEE2"), Epaulettes = new Color("#1D2228"), Radio = true, LongSleeves = true,
            ShoeColour = new Color("#121416"), Style = style, Build = 0.97f + (Roll(seed, 4, 5) * 0.05f),
        };
        return WithFace(look, seed, female, crew.Age, who.SkinIndex, neat: true);
    }

    /// <summary>
    /// A visitor: everyday clothes, a coat on until they have settled at the bedside, family share the
    /// patient's skin tone, and some carry flowers in.
    /// </summary>
    public static PersonLook Visitor(Visitor visitor, Patient? patient)
    {
        var seed = visitor.Id + 300_007;
        var settled = visitor.Activity is VisitorActivity.Visiting or VisitorActivity.Away;
        var look = Civilian(seed, visitor.Sex, visitor.Age, coat: !settled && CoatOn(seed, Roll(seed, 54, 3) != 0), bump: false) with
        {
            Flowers = visitor.Flowers && !settled,
            Teddy = false,
        };
        var family = patient is not null && visitor.Relation != "friend";
        return family ? look with { Skin = Patient(patient!).Skin } : look;
    }

    /// <summary>The blanket a parent sleeps under on the fold-out bed: a soft hospital-issue blue.</summary>
    public static readonly Color ParentBlanket = new("#9FA8DA");

    private static readonly Color[] BabyHats =
    {
        new("#F4C2D7"), new("#BFDDF5"), new("#F7E3A1"), new("#C8E6C9"), new("#E1D3F2"), new("#F6D1B8"),
    };

    /// <summary>A newborn: a white cellular blanket edged in the colour of their hat, and mum's skin tone.</summary>
    public static BabyLook Baby(Baby baby, Patient? mother)
    {
        var hat = BabyHats[(baby.Id * 5) % BabyHats.Length];
        var skin = mother is not null ? Patient(mother).Skin : SkinTones[(baby.Id * 3) % SkinTones.Length];
        return new BabyLook(hat.Lerp(new Color("#FAFAF7"), 0.7f), hat.Darkened(0.12f), hat, skin.Lightened(0.06f));
    }

    /// <summary>The blanket on a mother and baby ward bed: a soft lilac, to set the maternity unit apart.</summary>
    public static readonly Color MaternityBlanket = new("#B79CCB");

    /// <summary>Clinic patients have a soft lilac ring, so they stand apart from A&amp;E patients.</summary>
    public static readonly Color OutpatientRing = new("#9C8AD0", 0.85f);

    /// <summary>The blanket shows the patient's triage category at a glance.</summary>
    public static Color Blanket(TriageCategory? category) => category switch
    {
        TriageCategory.Red => Red,
        TriageCategory.Amber => Amber,
        TriageCategory.Green => Green,
        _ => new Color("#DCE3E9"),
    };

    /// <summary>The A&amp;E's blue cellular blanket. The triage colour shows on the wristband and the floor ring; the monitor shows the NEWS2 colour.</summary>
    public static readonly Color EdBlanket = new("#8DB3D9");

    /// <summary>The triage colour for a patient's wristband, or null (a plain white band) before triage.</summary>
    public static Color? Wristband(TriageCategory? category) => category is null ? null : Blanket(category);

    /// <summary>Ward patients have an ordinary hospital blanket: the ward isn't triaged.</summary>
    public static readonly Color WardBlanket = new("#5C8FC4");

    /// <summary>Bright blankets on the children's wards, a different one on each bed.</summary>
    public static readonly Color[] ChildrensBlankets = { new("#4FC3F7"), new("#F48FB1"), new("#AED581"), new("#FFB74D"), new("#CE93D8") };

    /// <summary>The blanket on a ward bed: lilac for mothers, bright colours for children, otherwise ward blue.</summary>
    public static Color WardBlanketFor(BlueprintHospital.Simulation.Simulation.HospitalSimulation sim, BlueprintHospital.Simulation.Hospital.CareSpace ward, BlueprintHospital.Simulation.Hospital.WardBed bed) =>
        sim.IsMotherAndBabyWard(ward) ? MaternityBlanket
        : sim.IsPaediatricWard(ward) ? ChildrensBlankets[Math.Max(0, System.Linq.Enumerable.ToList(ward.Beds).IndexOf(bed)) % ChildrensBlankets.Length]
        : sim.IsMentalHealthWard(ward) ? MentalHealthDuvets[Math.Max(0, System.Linq.Enumerable.ToList(ward.Beds).IndexOf(bed)) % MentalHealthDuvets.Length]
        : WardBlanket;

    /// <summary>Homely duvets on the mental health ward's beds: soft sage, oatmeal, dusky blue and heather.</summary>
    private static readonly Color[] MentalHealthDuvets = { new("#9DBFA8"), new("#D9CBB0"), new("#93AFC9"), new("#B9A7C9") };

    /// <summary>The blanket on an A&amp;E cubicle bed: bright on a children's cubicle, otherwise the A&amp;E blanket.</summary>
    public static Color CubicleBlanket(BlueprintHospital.Simulation.Simulation.HospitalSimulation sim, BlueprintHospital.Simulation.Hospital.CareSpace space) =>
        sim.IsChildrensEmergencyRoom(space) ? ChildrensBlankets[System.Linq.Enumerable.Sum(space.Id, c => (int)c) % ChildrensBlankets.Length] : EdBlanket;

    public static Color TriageRing(TriageCategory? category) => category switch
    {
        TriageCategory.Red => Red,
        TriageCategory.Amber => Amber,
        TriageCategory.Green => Green,
        _ => new Color("#FFFFFF", 0.8f),
    };
}

/// <summary>Vehicles on the hospital site.</summary>
public static class Vehicles
{
    // The ambulance sprite sheet is baked from a 3D model by tools/ArtBaker/bake_ambulance.py:
    // 16 headings across (0 = towards grid +x, then 22.5 degree steps), and 3 rows for the blue
    // lights (off, left on, right on). Keep these numbers in step with that script.
    private const string AmbulanceSheetPath = "res://Art/Vehicles/ambulance.png";
    private const int Headings = 16;
    private const int CellWidth = 576;
    private const int CellHeight = 400;
    private static readonly Vector2 Anchor = new(288, 232);

    // The simulation positions an ambulance by its front; the sprite is drawn about its centre.
    private const double FrontToCentre = 2.9;
    private const double Length = 11.6;
    private const double Width = 5.0;

    private static Texture2D? _ambulanceSheet;

    private static Texture2D AmbulanceSheet => _ambulanceSheet ??= GD.Load<Texture2D>(AmbulanceSheetPath);

    public static void Ambulance(CanvasItem c, WorldLayer world, AmbulanceVehicle ambulance)
    {
        var (x, y) = world.Interpolated(ambulance);
        var dir = ambulance.Facing;
        var centre = (X: x - (dir.X * FrontToCentre), Y: y - (dir.Y * FrontToCentre));

        // Soft shadow on the ground under the vehicle.
        var len = Math.Sqrt((dir.X * dir.X) + (dir.Y * dir.Y));
        var (fx, fy) = len < 1e-6 ? (1.0, 0.0) : (dir.X / len, dir.Y / len);
        var (nx, ny) = (-fy, fx);
        var (hl, hw) = ((Length / 2) + 0.2, (Width / 2) + 0.2);
        var shadow = new[]
        {
            IsoDraw.ToScreen(centre.X + (fx * hl) + (nx * hw), centre.Y + (fy * hl) + (ny * hw)),
            IsoDraw.ToScreen(centre.X + (fx * hl) - (nx * hw), centre.Y + (fy * hl) - (ny * hw)),
            IsoDraw.ToScreen(centre.X - (fx * hl) - (nx * hw), centre.Y - (fy * hl) - (ny * hw)),
            IsoDraw.ToScreen(centre.X - (fx * hl) + (nx * hw), centre.Y - (fy * hl) + (ny * hw)),
        };
        c.DrawColoredPolygon(Array.ConvertAll(shadow, p => p + new Vector2(3, 3)), new Color(0, 0, 0, 0.16f));

        // Pick the baked heading that matches the facing as it looks in the current view rotation.
        var (ox, oy) = IsoDraw.Rotate(0, 0);
        var (rx, ry) = IsoDraw.Rotate(fx, fy);
        var angle = Math.Atan2(ry - oy, rx - ox);
        var column = ((int)Math.Round(angle / (Math.Tau / Headings)) % Headings + Headings) % Headings;

        // Blue lights flash on an emergency run, alternating left and right.
        var flashing = ambulance.State is AmbulanceState.Driving or AmbulanceState.WaitingForBay
                       && world.Simulation.FindPatient(ambulance.PatientId) is { Triage: TriageCategory.Red or null };
        var row = flashing ? 1 + ((int)(world.Time * 6) % 2) : 0;

        var source = new Rect2(column * CellWidth, row * CellHeight, CellWidth, CellHeight);
        var at = IsoDraw.ToScreen(centre.X, centre.Y) - Anchor;
        c.DrawTextureRectRegion(AmbulanceSheet, new Rect2(at, new Vector2(CellWidth, CellHeight)), source);

        var labelPos = IsoDraw.ToScreen(centre.X, centre.Y) + new Vector2(-18, -36);
        c.DrawString(ThemeDB.FallbackFont, labelPos, ambulance.CallSign, HorizontalAlignment.Left, -1, 12, new Color("#1E5631"));
    }
}
