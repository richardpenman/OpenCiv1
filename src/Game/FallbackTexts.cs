using System.Text;

namespace OpenCiv1
{
	/// <summary>
	/// Replacement texts for the original text files (KING.TXT, HELP.TXT, BLURB0.TXT and so on).
	/// They are used only when the original file is missing from the resource folder, so the game
	/// can run without them. When the original file exists it is always read instead.
	/// The texts are written from scratch for OpenCiv1 and use the same section format as the
	/// original files: a "*KEY" line, then the text, then a blank line. "^" ends a line,
	/// lines starting with "_" are menu options, and $US, $THEM, $BUCKS, $RPLC1 and $RPLC2
	/// are replaced by the game (see LanguageTools.F0_2f4d_0471_ReplaceKeywords).
	/// </summary>
	public static class FallbackTexts
	{
		/// <summary>
		/// Opens a text resource for reading. The original file is used when it exists,
		/// otherwise the built-in replacement text (if there is one) is returned.
		/// </summary>
		/// <param name="fileName">The upper case file name, for example KING.TXT</param>
		/// <param name="skipBytes">Number of bytes to skip at the start of the original file (the section files start with an index table)</param>
		/// <param name="encoding">Text encoding</param>
		public static StreamReader OpenText(string fileName, long skipBytes, Encoding encoding)
		{
			string path = $"{OpenCiv1Game.ResourcePath}{fileName}";

			if (!File.Exists(path) && texts.TryGetValue(fileName.ToUpperInvariant(), out string? text))
			{
				return new StreamReader(new MemoryStream(encoding.GetBytes(text)), encoding);
			}

			FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read);
			stream.Seek(skipBytes, SeekOrigin.Begin);

			return new StreamReader(stream, encoding);
		}

		/// <summary>
		/// True if a built-in replacement exists for the given text file
		/// </summary>
		public static bool Exists(string fileName)
		{
			return texts.ContainsKey(fileName.ToUpperInvariant());
		}

		private static readonly Dictionary<string, string> texts = new()
		{
			["STORY.TXT"] = Story,
			["KING.TXT"] = King,
			["HELP.TXT"] = Help,
			["ERROR.TXT"] = Error,
			["PRODUCE.TXT"] = Produce,
			["BLURB0.TXT"] = Blurb0,
			["BLURB1.TXT"] = Blurb1,
			["BLURB2.TXT"] = Blurb2,
			["BLURB3.TXT"] = Blurb3,
			["BLURB4.TXT"] = Blurb4
		};

		// Story of the Earth: a line of "_" shows the next BIRTH picture. The number of text lines in each
		// part (3, 3, 8, 5, 6, 8, 10, 1) matches the timing table in MapInitAndIntro.
		// The blank lines at the end are needed, so the last line is shown.
		private const string Story =
			"""
			_
			Long ago, before time was counted,
			a cloud of dust and gas drifted
			in the dark.
			_
			Slowly the cloud drew together,
			and at its heart a young star
			began to burn.
			_
			Around the star, rocks collided
			and joined to form worlds.
			One of them was the Earth.
			Its surface was molten rock,
			and fire poured from countless
			volcanoes.
			Over the ages the planet cooled,
			and a crust of stone formed.
			_
			Rain fell for thousands of years,
			filling the low places with water.
			The first oceans were born,
			warm and shallow,
			rich with the stuff of life.
			_
			In those seas, tiny cells appeared.
			They grew, changed and multiplied.
			Some learned to use sunlight.
			Others learned to hunt.
			In time, the waters were full
			of living things.
			_
			Plants crept out onto the shore,
			and animals followed them.
			Fish grew legs and lungs.
			Reptiles spread across the land,
			and great beasts ruled
			the forests and plains.
			Then the world changed again,
			and the giants were gone.
			_
			Small, warm-blooded creatures survived.
			They grew clever and curious.
			Some came down from the trees
			and walked on two legs.
			They learned to shape stone,
			to tame fire,
			and to speak with one another.
			They gathered in small bands
			and wandered the land,
			waiting for a leader.
			_
			Your story begins now.





			""";

		private const string King =
			"""
			*NEWSA
			Local Chariot Team Wins Again!

			*NEWSB
			Scribes Strike Over Ink Shortage!

			*NEWSC
			New Bridge Opens, Ferrymen Furious.

			*NEWSD
			Royal Wedding Draws Huge Crowds!

			*NEWSE
			Tax Collectors Promise to Be Nicer.

			*NEWSF
			Astrologers Predict Bumper Harvest.

			*NEWSG
			Giant Turnip Wins County Fair!

			*NEWSH
			Market Prices Up, Merchants Smile.

			*NEWSI
			Philosophers Still Arguing, Poll Says.

			*NEWSJ
			Sea Serpent Sighting Denied by Navy.

			*NEWSK
			Inventor Says Wheel Can Be Improved.

			*NEWSL
			Royal Cook Reveals Secret Recipe!

			*NEWSM
			Weather Outlook: More Weather.

			*NEWSN
			Town Crier Loses Voice, Town Relieved.

			*EXCHANGE
			'Your people do not yet know^
			$RPLC1. Shall we trade^
			knowledge with one another?'^
			_'We have no need of $RPLC1.'^
			_'Agreed, let us trade.'

			*CANCEL
			Your friendship with the $THEM^
			insults us. We $RPLC1 that this^
			pact be torn up now!^
			_'We stand by the $THEM.'^
			_Tear up the pact with the $THEM.

			*TRIBUTE
			'Peace? With a nation as small^
			as yours? Hand over $BUCKS$,^
			and our armies stay home.'^
			_'Not one coin.'^
			_Hand over $BUCKS$^

			*TAKECIV
			'Teach our scholars $RPLC1,^
			and your little nation^
			may go on living.'^
			_'Never.'^
			_Share $RPLC1

			*PEACE
			'Our scribes have written a treaty^
			of peace between our peoples.^
			Will you put your seal on it?'^
			_No^
			_Yes, seal it

			*ATTITUDE
			Mind your tongue. Only our^
			patience keeps our legions home.^

			*PROVOKE
			'Enough! Your insults have^
			gone too far. This means WAR!'

			*REJECT
			'So our gift means nothing to^
			you? Then you will learn some^
			respect on the battlefield!'

			*RID
			'Your nation is a stain on the map,^
			and we mean to wipe it away.^
			This is WAR!'

			*MOBILIZE
			'So be it. Sound the drums and^
			gather the regiments: it is WAR!'

			*THREAT
			Choose your words with care,^
			envoy. What do you offer?^
			_Friendship to the $RPLC1.^
			_A joint war against a rival.^
			_Calm, in exchange for gold.^

			*NOCONTACT
			The $RPLC1? Our envoys have^
			never even met them.^

			*ATWAR
			Those $RPLC1? Our armies^
			are fighting them already.^

			*MERCENARY
			Pay us $BUCKS$, and our armies^
			will fall upon the $RPLC1.^
			_'Too costly.'^
			_Pay them^

			*UNFORTUNATE
			Sadly, your treasury cannot^
			cover the promise you made.^

			*PALACE
			A gift from grateful subjects:^
			volunteers arrive to add a^
			splendid new wing to the palace.^

			*HELPME
			The $THEM have invaded our^
			lands! Stand with us, and^
			$BUCKS$ will pay your troops.^
			_'This is not our fight.'^
			_Agreed. Break with the $THEM.

			*CRUSADE
			A call to arms against the $THEM!^
			Ride beside our knights, and we^
			shall $RPLC1 peace treaty^
			with your realm.^
			_'We decline.'^
			_Agreed. Break off from the $THEM.

			*GIVECIV
			Lay down your arms, and our^
			scholars will teach you $RPLC1.^
			_No deal^
			_Agreed, peace^

			*GIVECASH
			End this war, and $BUCKS$^
			in gold will be yours.^
			_No deal^
			_Agreed, peace^

			*GIVEMORE
			Please accept $BUCKS$ in gold^
			as a sign of our friendship.^

			*GROVEL
			Mercy, great one! We cannot win^
			this war. Take every coin we own^
			($BUCKS$) and every book in our^
			libraries, but spare our cities.^
			_No deal^
			_Agreed, peace^

			*TREATY
			$RPLC1 and $US envoys^
			sign the accord. Let the^
			borders be quiet.

			*GAPE
			Come and see what the $US^
			have achieved with $RPLC1.^
			Leave your spies at home!

			*LEADER
			The barbarian chief is ours!^
			His people buy him back for 100$.

			*SCHISM
			The fall of your capital has^
			sparked a civil war! Your empire^
			is now divided between $US^
			loyalists and $THEM rebels.

			*ESCHISM
			Their capital has fallen, and^
			the $US empire tears itself^
			apart: $US loyalists now^
			face $THEM rebels.

			*QUIZ
			A pretender says the throne^
			is his! Prove him wrong:^

			*QUIZ2
			The crowd jeers. Answer again,^
			and get it right this time!^

			*CORRECT
			The pretender is silenced.^
			Your crown is safe.^

			*INCORRECT
			Wrong again! Your people lose^
			faith in you, and your soldiers^
			go home.^

			*INIT
			Hail, $RPLC1! The $US elders^
			have chosen you as chief.^
			Guide this tribe wisely through^
			ages to come. Its hunters and^
			farmers already practice^
			Irrigation, Mining,^

			*TAXES
			Sire, the coffers are almost^
			bare! Taxes must go up, or^
			spending must come down.^

			*SPACE
			^
			$RPLC1.^
			Launch day.^
			Engines roar^
			and a starship^
			climbs past the moon,^
			carrying^
			$BUCKS0,000 $THEM^
			pioneers.^
			Long years of silence^
			follow.^
			$RPLC2.^
			Alpha Centauri^
			fills the screens.^
			Shuttles descend^
			to a fresh world.^
			$US,^
			the stars belong^
			to your people now.^
			Ages to come^
			will praise you!^

			*SPACE2
			^
			$RPLC1.^
			Launch day.^
			Engines roar^
			and a starship^
			climbs past the moon,^
			carrying^
			$BUCKS0,000 $THEM^
			pioneers.^
			Long years of silence^
			follow.^
			$RPLC2.^
			Alpha Centauri^
			fills the screens.^
			Shuttles descend^
			to a fresh world.^
			$US,^
			another people^
			won the race^
			to the stars. Still,^
			your nation's tale^
			deserves telling.^

			*ARCH
			Ages pass.^
			Diggers uncover^
			a buried city.^
			Pottery, streets,^
			records of $RPLC1:^
			your people were here.^
			Carved over a gate^
			they read these words:^
			$US WILL BE BACK!^

			*FAME
			The Hall of Fame now holds your^
			name. Play on? (Scores after this^
			point are not recorded.)^
			_Finish here.^
			_Play on.^

			*LOMEM
			Memory is low. Free: $RPLC1.^
			Continue at your own risk.^

			*D1
			Sickness sweeps $RPLC1!^
			Graves fill fast. Clean water^
			from an AQUEDUCT would help.^

			*D2
			A great flood drowns the streets^
			of $RPLC1! Next season, CITY WALLS^
			might hold the angry river back.^

			*D3
			Ash and lava rain on $RPLC1!^
			A TEMPLE might calm the gods.^

			*D4
			$RPLC1 goes hungry!^
			Many starve this year.^

			*D5
			Flames gut $RPLC1!^
			Nothing is left of $US.^
			Water from an AQUEDUCT could^
			have stopped the blaze.^

			*D6
			Sea raiders loot $RPLC1!^
			Its stores are emptied.^
			BARRACKS would stop them.^

			*REV
			Overthrow the government?^
			Anarchy will follow for a while.^
			_Keep things as they are.^
			_Start the revolution!^

			*UMAX
			Sire, our armies have grown too^
			large to feed and pay. Disband an^
			old regiment, then raise a new one.

			*PMAX
			Sire, our governors are^
			overwhelmed. Abandon a town^
			before founding another.

			*END
			*END

			""";

		// Civilization notes are drawn in a narrow box, so lines end with "^" and stay short
		private const string Help =
			"""
			*FIRSTMOVE
			Step one: pick a home. A city on^
			a river or coast, near grassland^
			or a bonus resource, will thrive.^

			*BUILDCITY
			Fertile land and fresh water^
			nearby: an ideal site to settle.^
			Press 'b' to build here.^

			*FIRSTPRODUCT
			Time to choose this city's first^
			project. One item is built at a^
			time, and you can switch later.^
			Click 'CHANGE' on the next screen.^

			*FIRSTCIV
			Now pick a field of study for^
			your wise men. Trade from your^
			cities pays for their work.^

			*FIRSTUNIT1
			A new soldier stands ready.^
			Steer it with the arrow keys;^
			the ORDERS menu lists what^
			else it can do.^

			*FIRSTUNIT2
			Tip: a city with no garrison is^
			an easy prize. Fortify a unit^
			in each one. For attacks,^
			Legions, Chariots and Catapults^
			work well, while Settlers do^
			the building work.^

			*MINING
			There is ore under this rocky^
			ground. Dig a mine ('m') and^
			$US gains extra shields.^

			*IRRIGATE
			Water these fields ('i') and^
			$US will have more to eat.^

			*ROAD
			Roads on this square ('r') would^
			boost $US's commerce and^
			speed up your armies.^

			*MONARCHY
			New option: MONARCHY! A king^
			gets more work out of your^
			people, though troops cost more.^
			Choose Revolution in the GAME^
			menu to adopt it.^

			*LAND
			LAND MASS:^
			^
			- Large: wide continents, neighbors meet early.^
			- Small: scattered islands, peoples grow alone.^
			- Normal: some of each.^

			*TEMPERATURE
			TEMPERATURE:^
			^
			- Warm worlds: deserts spread, ice shrinks.^
			- Cool worlds: ice and tundra spread.^
			- Temperate: no type is favored.^

			*CLIMATE
			CLIMATE:^
			^
			- Wet: rain feeds Jungle, Swamp and Rivers.^
			- Arid: dry land, so Desert and Plains spread.^
			- Normal: no type is favored.^

			*AGE
			AGE:^
			^
			- 3 billion years: big uniform regions.^
			- 5 billion years: patchwork terrain.^
			- 4 billion years: in between.^

			*HELP1
			TIPS FOR RULERS (1):^
			^
			Every city needs a defender.^
			Two are safer than one.^
			^
			Found new cities, but also take^
			time to improve the ones you have.^
			^
			Grow only as fast as your army^
			can protect you. Danger can^
			appear without warning.^

			*HELP2
			TIPS FOR RULERS (2):^
			^
			Bully the weak, befriend the strong.^
			^
			Around size six, Monarchy pays off.^
			^
			Diplomats gather news.^
			Caravans earn trade income.^

			*DISORDER
			Riots! Too few happy people in^
			this city. Until order returns, it^
			neither grows nor builds. Fixes:^
			entertainers, troops in town,^
			Temples, Cathedrals, Colosseums,^
			or a higher Luxury rate.^

			*SCHISM
			Rumor says the $THEM empire is^
			fragile. Take their capital, and^
			it may break apart!^

			*END

			""";

		private const string Error =
			"""
			*ZOC
			Zone of control: you may not^
			slip between two squares that^
			touch enemy units. Exempt:^
			Diplomats, Caravans, ships,^
			aircraft, and moves into or^
			out of cities.^

			*TRIREME
			Storms sank a trireme far from^
			shore. Keep these ships hugging^
			the coast at the end of each move.^

			*FUEL
			Crash! Its tanks ran dry. Plan^
			flights so planes can refuel:^
			one turn aloft for Fighters and^
			Nuclear units, two for Bombers.^
			Cities and Carriers refuel them.

			*AMPHIB
			Troops cannot fight from a boat.^
			Unload them first.^

			*FIGHTER
			That target is airborne. Only^
			FIGHTERS can reach it.^

			*OCCUPY
			Ships and aircraft cannot take^
			a city. Send in land troops.^

			*PILLAGE
			You cannot pillage a city square.^
			Diplomats, Caravans, Fighters and^
			ships cannot pillage.^

			*SETTLERS
			Only Settlers can do this.^

			*NOWATER
			Dry ground: there is no Ocean,^
			River or irrigated neighbor^
			to feed water into ditches here.^
			(City squares do not count.)^

			*NOMINE
			You cannot build a mine on^
			this kind of terrain.^

			*NOIRR
			Ditches will not work on this^
			ground. Try other land.^

			*ADDCITY
			That city is already size 10^
			or more. It cannot take in^
			more Settlers.^

			*END

			""";

		// Advisor suggestions, the key is the unit or improvement name and $RPLC1 is replaced by it
		private const string Produce =
			"""
			*Temple
			*Cathedral
			*Colosseum
			I recommend: $RPLC1.^
			It will calm the unhappy people.

			*Barracks
			I recommend: $RPLC1.^
			Better soldiers from day one.

			*Granary
			I recommend: $RPLC1.^
			It will help the city grow.

			*MarketPlace
			*Bank
			I recommend: $RPLC1.^
			It will strengthen our economy.

			*Library
			*University
			I recommend: $RPLC1.^
			It will speed up our research.

			*Courthouse
			*Palace
			I recommend: $RPLC1.^
			It will reduce corruption.

			*City Walls
			I recommend: $RPLC1.^
			They will protect us from attack.

			*Aqueduct
			I recommend: $RPLC1.^
			Without fresh water we stop at 10.

			*Mass Transit
			*Recycling Cntr.
			I recommend: $RPLC1.^
			The air and rivers need cleaning.

			*Factory
			*Mfg. Plant
			*Power Plant
			*Hydro Plant
			*Nuclear Plant
			I recommend: $RPLC1.^
			It will raise our production.

			*SDI Defense
			I recommend: $RPLC1.^
			It will shield us from nuclear attack.

			*SS Structural
			*SS Component
			*SS Module
			I recommend: $RPLC1.^
			It will help us reach the stars.

			*Settlers
			I recommend: $RPLC1.^
			They can found cities and improve land.

			*Militia
			*Phalanx
			*Musketeers
			*Riflemen
			*Mech. Inf.
			I recommend: $RPLC1.^
			It will strengthen our defenses.

			*Legion
			*Cavalry
			*Knights
			*Catapult
			*Cannon
			*Chariot
			*Armor
			*Artillery
			I recommend: $RPLC1.^
			It will give us attacking power.

			*Fighter
			*Bomber
			I recommend: $RPLC1.^
			It will give us power in the air.

			*Trireme
			*Sail
			*Frigate
			*Ironclad
			*Cruiser
			*Battleship
			*Submarine
			*Carrier
			*Transport
			I recommend: $RPLC1.^
			It will extend our reach at sea.

			*Nuclear
			I recommend: $RPLC1.^
			No enemy could stand against it.

			*Diplomat
			I recommend: $RPLC1.^
			It can spy on and bargain with rivals.

			*Caravan
			I recommend: $RPLC1.^
			It can open trade routes.

			*Pyramids
			*Hanging Gardens
			*Colossus
			*Lighthouse
			*Great Library
			*Oracle
			*Great Wall
			*Magellan's Expedition
			*Michelangelo's Chapel
			*Copernicus' Observatory
			*Shakespeare's Theatre
			*Isaac Newton's College
			*J.S.Bach's Cathedral
			*Darwin's Voyage
			*Hoover Dam
			*Women's Suffrage
			*Manhattan Project
			*United Nations
			*Apollo Program
			*SETI Program
			*Cure for Cancer
			I recommend: $RPLC1.^
			A wonder will bring us glory.

			*END

			""";

		// Encyclopedia: technology advances
		private const string Blurb0 =
			"""
			*ADVANCED FLIGHT
			Better engines and airframes let aircraft fly farther and carry heavier loads.

			*ALPHABET
			A small set of symbols that can spell out any word. It is the first step
			toward writing and record keeping.

			*ASTRONOMY
			Careful study of the sun, moon and stars lets people track the seasons and
			predict events in the sky.

			*ATOMIC THEORY
			The idea that all matter is built from tiny particles. It opens the way to
			modern physics.

			*AUTOMOBILE
			Engine-powered vehicles change how people travel, work and fight.

			*BANKING
			Banks keep savings safe and lend money, letting trade and building grow faster.

			*BRIDGE BUILDING
			Engineers learn to span rivers safely, so roads can cross them.

			*BRONZE WORKING
			Mixing copper and tin gives a hard metal for tools, weapons and statues.

			*CEREMONIAL BURIAL
			Honoring the dead with rites and tombs is an early sign of belief in
			something beyond daily life.

			*CHEMISTRY
			The study of substances and how they combine, react and change.

			*CHIVALRY
			A code of honor for mounted warriors that shapes the age of knights.

			*CODE OF LAWS
			Written rules that apply to everyone bring order to a growing society.

			*COMBUSTION
			Burning fuel inside an engine gives power to new machines on land and sea.

			*COMMUNISM
			A political idea in which the state owns the land and factories and plans
			the economy for all.

			*COMPUTERS
			Machines that store and process information at great speed.

			*CONSCRIPTION
			The state calls up large numbers of citizens to serve in the army.

			*CONSTRUCTION
			Mortar, concrete and careful planning make large, lasting buildings possible.

			*CURRENCY
			Coins of agreed value make buying and selling far easier than barter.

			*DEMOCRACY
			Citizens choose their leaders by vote and share in running the state.

			*ELECTRICITY
			Electric current brings light, power and fast communication.

			*ELECTRONICS
			Control of small electric currents leads to radio and many new devices.

			*ENGINEERING
			Science put to work building machines and great structures.

			*EXPLOSIVES
			Powerful blasting compounds let workers move earth and rock with ease.

			*FEUDALISM
			Land is granted in return for loyalty and military service, binding lords
			and vassals together.

			*FLIGHT
			Powered aircraft take to the skies for the first time.

			*FUSION POWER
			Joining light atoms releases huge amounts of clean energy.

			*GENETIC ENGINEERING
			Scientists learn to change the building blocks of life to fight disease.

			*GUNPOWDER
			An explosive powder that makes firearms possible and changes warfare.

			*HORSEBACK RIDING
			Tamed horses give people speed for travel, herding and war.

			*INDUSTRIALIZATION
			Factories and machines replace hand work and turn out goods in huge numbers.

			*INVENTION
			A spirit of tinkering and new ideas leads to clever devices of every kind.

			*IRON WORKING
			Smelting iron gives strong, cheap metal for tools and weapons.

			*LABOR UNION
			Workers join together to bargain for better pay and conditions.

			*LITERACY
			Reading and writing spread from a few scribes to many citizens.

			*MAGNETISM
			The compass points north, making long sea voyages much safer.

			*MAPMAKING
			Charts of land and coast help travelers and sailors find their way.

			*MASONRY
			Cutting and stacking stone makes strong walls and lasting buildings.

			*MASS PRODUCTION
			Assembly lines make goods quickly and cheaply in vast numbers.

			*MATHEMATICS
			Numbers and geometry help with trade, building and siege engines.

			*MEDICINE
			The study of the body and its illnesses, with the aim of healing the sick.

			*METALLURGY
			Better knowledge of metals leads to stronger alloys and the first cannons.

			*MONARCHY
			Rule by a royal family, with power passed from parent to child.

			*MYSTICISM
			Belief in hidden forces and spirits, often led by priests and oracles.

			*NAVIGATION
			Sailors learn to steer by the stars and cross open water.

			*NUCLEAR FISSION
			Splitting heavy atoms releases enormous energy, for good or for harm.

			*NUCLEAR POWER
			Fission reactors make electricity and drive ships across the seas.

			*PHILOSOPHY
			Thinkers question the world around them and search for truth through reason.

			*PHYSICS
			The study of motion, force and energy, the rules of the natural world.

			*PLASTICS
			Light, cheap and easy to shape, plastics find a use almost everywhere.

			*POTTERY
			Clay pots for grain, water and oil make it easier to store food.

			*RAILROAD
			Steam trains on iron rails carry people and goods quickly over land.

			*RECYCLING
			Waste is collected and used again, reducing pollution.

			*REFINING
			Crude oil is turned into fuels and many useful products.

			*RELIGION
			Organized faith with shared beliefs, temples and clergy.

			*ROBOTICS
			Machines that work on their own take over many tasks in factories and war.

			*ROCKETRY
			Rockets carry loads high into the sky and beyond.

			*SPACE FLIGHT
			Vehicles leave the planet and travel into space.

			*STEAM ENGINE
			Steam power drives pumps, mills, ships and trains.

			*STEEL
			Strong steel makes modern ships, bridges and buildings possible.

			*SUPERCONDUCTOR
			Materials that carry current with no loss open the way to new energy and
			defense systems.

			*THE CORPORATION
			Large companies owned by many shareholders take on huge projects.

			*THE REPUBLIC
			Citizens elect representatives to govern on their behalf.

			*THE WHEEL
			Wheels make carts and chariots, so loads and soldiers move faster.

			*THEORY OF GRAVITY
			All objects pull on one another. This simple law explains how the planets move.

			*TRADE
			Merchants carry goods between cities, spreading wealth and ideas.

			*UNIVERSITY
			Centers of learning where scholars teach and do research.

			*WRITING
			Marks on clay, stone or paper keep records, laws and stories.

			*FUTURE TECH.
			Advances beyond today's science. Each one adds to your score.

			*END

			""";

		// Encyclopedia: city improvements and wonders. "*NAME" is the description, "*NAME2" the game effect.
		private const string Blurb1 =
			"""
			*PALACE
			The seat of government, where the ruler lives and the state is run.

			*PALACE2
			Corruption grows with distance from the Palace.

			*BARRACKS
			A place to drill soldiers and keep them ready for war.

			*BARRACKS2
			Units built in this city start as veterans.

			*GRANARY
			A storehouse that keeps the harvest safe for leaner times.

			*GRANARY2
			When the city grows, half of its food is kept. Protects against famine.

			*TEMPLE
			A house of worship that brings comfort to the people.

			*TEMPLE2
			Makes one unhappy citizen content, two with Mysticism. The Oracle doubles this.

			*MARKETPLACE
			A central square where farmers and merchants trade goods.

			*MARKETPLACE2
			Luxury +50%, tax +50%.

			*LIBRARY
			A collection of books and scrolls that keeps knowledge safe.

			*LIBRARY2
			Raises science by 50%.

			*COURTHOUSE
			A place where judges settle disputes and uphold the law.

			*COURTHOUSE2
			Corruption here: -50%.

			*CITY WALLS
			Thick stone walls that ring the city and keep enemies out.

			*CITY WALLS2
			Defense x3 against land units. Attacks cost the city no citizens.

			*AQUEDUCT
			Channels that bring fresh water from far away.

			*AQUEDUCT2
			Needed for size 11 and up.

			*BANK
			A safe place to keep money and arrange loans.

			*BANK2
			Luxury +50%, tax +50% (on top of a Marketplace).

			*CATHEDRAL
			A great church that inspires and calms large crowds.

			*CATHEDRAL2
			Calms 4 unhappy citizens.

			*UNIVERSITY
			A school of higher learning, home to scholars and researchers.

			*UNIVERSITY2
			Raises science by a further 50%.

			*COLOSSEUM
			An arena for games and shows to entertain the crowds.

			*COLOSSEUM2
			Calms 3 unhappy citizens.

			*RECYCLING CNTR.
			A plant that reuses waste instead of dumping it.

			*RECYCLING CNTR.2
			Industrial pollution: -66%.

			*FACTORY
			A large workshop full of machines that greatly raises output.

			*FACTORY2
			Shields +50%.

			*MFG. PLANT
			A modern, highly automated factory.

			*MFG. PLANT2
			Shields +100%.

			*POWER PLANT
			Burns coal or oil to supply electricity to industry.

			*POWER PLANT2
			Raises Factory output by 50%, but causes heavy pollution.

			*HYDRO PLANT
			Uses falling water to make clean electricity.

			*HYDRO PLANT2
			Raises Factory output by 50% and reduces pollution.

			*NUCLEAR PLANT
			Uses nuclear fission to make electricity.

			*NUCLEAR PLANT2
			Raises Factory output by 50% with little pollution, but a meltdown is possible.

			*MASS TRANSIT
			Buses, trams and trains that move citizens around the city.

			*MASS TRANSIT2
			Cancels the pollution made by citizens.

			*SDI DEFENSE
			A shield of lasers and missiles against nuclear attack.

			*SDI DEFENSE2
			Nuclear attacks on this city fail.

			*SS MODULE
			Living quarters, life support and solar panels for a spaceship.

			*SS MODULE2
			Each weighs 1,600 tons (solar panels 400 tons). A ship may have four of each type.

			*SS COMPONENT
			Engines and fuel tanks that drive a spaceship.

			*SS COMPONENT2
			Each weighs 400 tons. A ship may have eight of each type.

			*SS STRUCTURAL
			The frame that holds a spaceship together.

			*SS STRUCTURAL2
			Each weighs 100 tons. A ship may have up to 39 of them.

			*PYRAMIDS
			Huge stone tombs built to honor the rulers of a mighty kingdom.

			*PYRAMIDS2
			You may change government without Anarchy and choose any government.
			Ends with Communism.

			*HANGING GARDENS
			Terraced gardens, said to be a marvel of the ancient world.

			*HANGING GARDENS2
			One extra happy citizen in every city. Ends with Invention.

			*COLOSSUS
			A giant bronze statue guarding a busy harbor.

			*COLOSSUS2
			One extra trade in each square of this city that has trade.
			Ends with Electricity.

			*LIGHTHOUSE
			A tall tower whose fire guides ships safely into port.

			*LIGHTHOUSE2
			Ships move one extra square each turn. Ends with Magnetism.

			*GREAT LIBRARY
			A vast collection of the known world's writings.

			*GREAT LIBRARY2
			Until University: any advance known by 2 rivals is yours too.

			*ORACLE
			A shrine where priests were said to see the future.

			*ORACLE2
			Temples work twice as well. Until Religion.

			*GREAT WALL
			A defensive wall stretching along the frontier.

			*GREAT WALL2
			Until Gunpowder: rivals keep asking for peace.

			*MAGELLAN'S EXPEDITION
			The first voyage to sail all the way around the world.

			*MAGELLAN'S EXPEDITION2
			Ships move one extra square each turn.

			*MICHELANGELO'S CHAPEL
			A chapel famed for its painted ceiling.

			*MICHELANGELO'S CHAPEL2
			Makes Cathedrals more effective. Ends with Communism.

			*COPERNICUS' OBSERVATORY
			An observatory honoring the man who put the sun at the center of the heavens.

			*COPERNICUS' OBSERVATORY2
			Science x2 here. Until Automobile.

			*SHAKESPEARE'S THEATRE
			A playhouse for some of the most famous plays ever written.

			*SHAKESPEARE'S THEATRE2
			No citizen in this city is unhappy. Ends with Electronics.

			*ISAAC NEWTON'S COLLEGE
			A college honoring the scientist who explained gravity.

			*ISAAC NEWTON'S COLLEGE2
			Makes Libraries and Universities more effective. Ends with Nuclear Fission.

			*J.S.BACH'S CATHEDRAL
			A cathedral filled with the music of a great composer.

			*J.S.BACH'S CATHEDRAL2
			Two fewer unhappy citizens in each city on this continent.

			*DARWIN'S VOYAGE
			A voyage of discovery that changed our view of life on Earth.

			*DARWIN'S VOYAGE2
			Instant research: 2 free advances.

			*HOOVER DAM
			A giant dam that powers a whole region.

			*HOOVER DAM2
			Works as a Hydro Plant in every city on this continent.

			*WOMEN'S SUFFRAGE
			The right of women to vote and take part in government.

			*WOMEN'S SUFFRAGE2
			Under Republic or Democracy, each unit away from home causes one less
			unhappy citizen.

			*MANHATTAN PROJECT
			A secret program that built the first atomic bomb.

			*MANHATTAN PROJECT2
			Nuclear units can be built.

			*UNITED NATIONS
			An assembly where nations meet to settle their disputes.

			*UNITED NATIONS2
			Rivals keep asking for peace.

			*APOLLO PROGRAM
			The program that first sent people to the moon.

			*APOLLO PROGRAM2
			Spaceships can be built, and every city on the map is revealed.

			*SETI PROGRAM
			A search for signals from other worlds.

			*SETI PROGRAM2
			Science +50% everywhere.

			*CURE FOR CANCER
			A medical triumph over one of humanity's worst diseases.

			*CURE FOR CANCER2
			All cities: one more citizen is happy.

			*END

			""";

		// Encyclopedia: units. "*NAME" is the description, "*NAME2" the game notes.
		private const string Blurb2 =
			"""
			*SETTLERS
			Pioneers who found new cities and improve the land around them.

			*SETTLERS2
			Jobs: found or join cities; roads, railroads, irrigation, mines and
			fortresses; pollution cleanup.

			*MILITIA
			Ordinary citizens armed to defend their homes.

			*MILITIA2
			Replaced by Musketeers.

			*PHALANX
			Spearmen fighting in a tight block that is hard to break.

			*PHALANX2
			Replaced by Musketeers.

			*LEGION
			Well trained foot soldiers with sword and shield.

			*LEGION2
			Replaced by Riflemen.

			*MUSKETEERS
			Soldiers armed with early firearms.

			*MUSKETEERS2
			Replaced by Riflemen.

			*RIFLEMEN
			Infantry with accurate rifles, strong in defense.

			*RIFLEMEN2
			Never becomes obsolete.

			*CAVALRY
			Fast soldiers who fight on horseback.

			*CAVALRY2
			Replaced by Riflemen.

			*KNIGHTS
			Armored warriors on heavy horses.

			*KNIGHTS2
			Replaced by Armor.

			*CATAPULT
			A siege engine that hurls heavy stones.

			*CATAPULT2
			Replaced by Cannon.

			*CANNON
			A gun firing iron balls that can batter down walls.

			*CANNON2
			Replaced by Artillery.

			*CHARIOT
			A light war cart pulled by horses.

			*CHARIOT2
			Replaced by Knights.

			*ARMOR
			Tanks with heavy guns and thick plating.

			*ARMOR2
			Three attacks per turn.

			*MECH. INF.
			Infantry carried into battle in armored vehicles.

			*MECH. INF.2
			Three attacks per turn.

			*ARTILLERY
			Long range guns for breaking strong defenses.

			*ARTILLERY2
			City Walls give no protection against it.

			*FIGHTER
			A fast aircraft built to control the skies.

			*FIGHTER2
			Must end each turn in a city or on a Carrier. The only unit that can
			attack aircraft.

			*BOMBER
			A heavy aircraft that drops bombs on targets below.

			*BOMBER2
			City Walls do not help against it. Back in a city or Carrier by turn two.
			Vision 2. An attack uses up its moves.

			*TRIREME
			An oared warship of the ancient seas.

			*TRIREME2
			Carries two units. May be lost if it ends a turn away from land.
			Replaced by Sail.

			*SAIL
			A sailing ship for trade and exploration.

			*SAIL2
			Carries three units. Replaced by Frigate.

			*FRIGATE
			A fast, well armed sailing warship.

			*FRIGATE2
			Carries four units. Replaced by Transport.

			*IRONCLAD
			A steam warship protected by iron plates.

			*IRONCLAD2
			Replaced by Cruiser.

			*CRUISER
			A fast modern warship.

			*CRUISER2
			Sees two squares away and can bombard units on the coast.

			*BATTLESHIP
			The largest and most heavily armed warship.

			*BATTLESHIP2
			Sees two squares away and can bombard units on the coast.

			*SUBMARINE
			A warship that moves and attacks beneath the waves.

			*SUBMARINE2
			Sees two squares away.

			*CARRIER
			A floating airfield for aircraft.

			*CARRIER2
			Carries up to eight air or Nuclear units. Sees two squares away.

			*TRANSPORT
			A large ship for moving troops.

			*TRANSPORT2
			Room for 8 units.

			*NUCLEAR
			A missile with a nuclear warhead.

			*NUCLEAR2
			Must end each turn in a city or on a Carrier. Ignores zones of control
			and cannot be seen by enemies.

			*DIPLOMAT
			An envoy who can negotiate, spy and stir up trouble.

			*DIPLOMAT2
			Can move past enemy units without being stopped.

			*CARAVAN
			Traders carrying goods between cities.

			*CARAVAN2
			Can move past enemy units without being stopped. Opens trade routes and
			helps build Wonders.

			*END

			""";

		// Encyclopedia: terrain types have no text (the page draws only its facts, as the original's)
		private const string Blurb3 =
			"""
			*END

			""";

		// Encyclopedia: game concepts. "*NAME" is the description, "*NAME2" the rules.
		private const string Blurb4 =
			"""
			*ROADS
			Paths that link cities and speed up travel.

			*ROADS2
			Built by Settlers (R key). Moving along a road costs 1/3 of a movement point.
			Roads cross rivers only after Bridge Building. They add trade on Grassland,
			Plains and Desert.

			*RAILROADS
			Iron tracks that carry units across the land in no time.

			*RAILROADS2
			Built by Settlers on an existing road (R key). Moving along a railroad is
			free. Adds 50% (rounded down) to the output of the square.

			*IRRIGATION
			Ditches that bring water to farmland.

			*IRRIGATION2
			Adds food. The square must be next to Ocean, River or another irrigated
			square. Built by Settlers (I key).

			*MINING
			Digging into the earth for stone and ore.

			*MINING2
			Adds production: Hills +3, Desert and Mountains +1. Built by Settlers (M key).

			*FORTIFY
			A unit digs in to hold its ground.

			*FORTIFY2
			A fortified unit defends 50% better (F key).

			*FORTRESS
			A strong point built outside a city.

			*FORTRESS2
			Settlers build it (F key) outside cities. Defense x2, and a defeat kills
			only one unit at a time.

			*PILLAGE
			Units can wreck the improvements on a square.

			*PILLAGE2
			Removes irrigation or mines (Shift+P). The unit needs moves left.

			*DISBAND
			Units that are no longer needed can be sent home.

			*DISBAND2
			Press Shift+D or use the Orders menu to remove the unit.

			*VETERAN UNITS
			Battle-hardened troops fight better than raw recruits.

			*VETERAN UNITS2
			Bonus: +50% in combat. Comes from Barracks training or from a victory.

			*ANARCHY
			Without a government, order breaks down.

			*ANARCHY2
			No taxes or science. Squares that make 3 or more of anything make one less.
			Troops in a city keep order.

			*DESPOTISM
			Rule by one person with absolute power.

			*DESPOTISM2
			Squares that make 3 or more of anything make one less. Units up to city size
			cost nothing. Troops in a city keep order.

			*MONARCHY
			Rule by a king or queen, supported by a court of nobles.

			*MONARCHY2
			No output penalty. Each unit costs 1 shield. Troops in a city keep order.

			*COMMUNISM
			Rule by one party in the name of the workers.

			*COMMUNISM2
			Each unit costs 1 shield. Troops in a city keep order. Corruption is the
			same in all cities.

			*REPUBLIC
			Citizens elect leaders to govern for them.

			*REPUBLIC2
			+1 trade in squares that have trade. Peace offers must be accepted.
			Troops away from home cause unhappiness. Each unit costs 1 shield.

			*DEMOCRACY
			Power belongs to the people, who vote on how they are ruled.

			*DEMOCRACY2
			As Republic, but with no corruption. Civil disorder can bring down the
			government.

			*POLLUTION
			Industry and crowded cities foul the land and air.

			*POLLUTION2
			Settlers clean it up (P key). Too much pollution leads to global warming.

			*SENTRY
			A unit stands guard and waits.

			*SENTRY2
			Press S. The unit wakes when an enemy comes near or when you click on it.

			*LUXURIES
			Trade spent on comforts keeps citizens happy.

			*LUXURIES2
			Marketplaces, Banks and Entertainers add luxuries.

			*TAXES
			Money raised to pay for the state.

			*TAXES2
			Marketplaces, Banks and Taxmen add tax income.

			*SCIENCE
			Trade spent on research brings new advances.

			*SCIENCE2
			Libraries, Universities, some Wonders and Scientists add science.

			*TRADE ROUTES
			Regular trade between two cities brings a lasting income.

			*TRADE ROUTES2
			Set up by Caravans.

			*END

			""";
	}
}
