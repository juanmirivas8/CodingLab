export type Source = 'libro' | 'juego' | 'lore';

export interface Era {
    id: string;
    name: string;
    span: string;
    lede: string;
}

export interface TimelineEvent {
    eraId: string;
    date: string;
    source: Source;
    key: boolean; // key events get a highlighted dot
    title: string;
    description: string;
    work: string; // book/game the event comes from, may be empty
}

export const SOURCE_LABELS: Record<Source, string> = {
    libro: 'Libros',
    juego: 'Juegos',
    lore: 'Lore antiguo'
};

export const ERAS: Era[] = [
    { id: 'antiguos', name: 'Mundos antiguos', span: 'Antes de la Conjunción', lede: 'Enanos, gnomos y elfos se reparten un Continente sin humanos ni monstruos de otras esferas.' },
    { id: 'conjuncion', name: 'La Conjunción', span: 'c. 230 a.R. – 1 d.R.', lede: 'El cataclismo que trajo la magia, los monstruos y, según algunos, a la propia humanidad.' },
    { id: 'humanos', name: 'Humanos y elfos', span: 'c. 760 – siglo XI', lede: 'Los exiliados desembarcan, se expanden y arrinconan a los Antiguos Pueblos.' },
    { id: 'brujos', name: 'La era de los brujos', span: 'Siglos XI – XIII', lede: 'Nacen los cazadores mutantes, y con ellos los protagonistas de la saga.' },
    { id: 'saga', name: 'La saga', span: '1248 – 1268', lede: 'Los hechos de los siete libros: Geralt, Yennefer, Ciri y dos guerras contra Nilfgaard.' },
    { id: 'juegos', name: 'Los juegos', span: '1270 – c. 1275', lede: 'Geralt vuelve de entre los muertos, sin memoria, a un Norte de nuevo en guerra.' }
];

const ev = (
    eraId: string, date: string, source: Source, key: 0 | 1,
    title: string, description: string, work = ''
): TimelineEvent => ({ eraId, date, source, key: key === 1, title, description, work });

export const EVENTS: TimelineEvent[] = [
    ev('antiguos', 'Milenios antes', 'lore', 0, 'Enanos y gnomos', 'Los primeros pueblos conocidos del Continente viven en montañas y colinas, siglos antes de que llegue nadie más.'),
    ev('antiguos', 'Milenios antes', 'lore', 1, 'Llegan los Aen Seidhe', 'Los elfos desembarcan en sus barcos blancos, se asientan en los valles y empujan a los enanos hacia las montañas.'),
    ev('conjuncion', 'c. 230 a.R.', 'lore', 1, 'La Conjunción de las Esferas', 'Varios mundos chocan y, al separarse, dejan atrapados en el Continente a necrófagos, vampiros y otras criaturas, junto con el Caos: la magia. Algunas tradiciones sostienen que los humanos llegaron también así.'),
    ev('conjuncion', 'Antigüedad', 'lore', 0, 'La profecía de Itlina', 'La vidente élfica anuncia el Tiempo del Desprecio, la llegada de la Escarcha Blanca y el papel de una heredera de la Sangre Antigua.'),
    ev('conjuncion', '1 d.R.', 'lore', 0, 'La Resurrección', 'Un suceso misterioso, apenas mencionado, del que parte el calendario humano.', 'Estación de tormentas'),
    ev('humanos', 'c. 760', 'lore', 1, 'El Primer Desembarco', 'Los exiliados nórdicos llegan en barco a las desembocaduras del Yaruga y el Pontar y fundan los primeros asentamientos humanos.'),
    ev('humanos', 'Siglos VIII–X', 'lore', 0, 'La expansión humana', 'Los humanos se multiplican, talan bosques y entran en guerra con los elfos, que acaban replegados en montañas y bosques como Brokilon o el Valle de las Flores.'),
    ev('humanos', 'c. siglo XI', 'lore', 1, 'Lara Dorren y Cregennan', 'El amor prohibido entre la elfa portadora del Gen Antiguo y un hechicero humano termina en tragedia. Su hija Riannon, adoptada por la reina Cerro de Redania, inicia el linaje que llega hasta Ciri.'),
    ev('brujos', 'Siglos antes de la saga', 'lore', 1, 'Los primeros brujos', 'Los hechiceros crean mutantes para cazar monstruos mediante las Pruebas de las Hierbas. Kaer Morhen, la fortaleza de la Escuela del Lobo, se convierte en su hogar.'),
    ev('brujos', 'c. siglo XII', 'lore', 0, 'La rebelión de Falka', 'Una princesa de Redania, descendiente de Lara, desata una rebelión sangrienta en Temeria. Su figura persigue a Ciri en sus pesadillas.', 'La sangre de los elfos'),
    ev('brujos', '1173', 'libro', 0, 'Nace Yennefer', 'Nace en Vengerberg, en Aedirn, con una joroba. Su talento mágico la lleva a Aretusa, la escuela de hechiceras de Tissaia de Vries.'),
    ev('brujos', 'Décadas antes', 'lore', 0, 'El asalto a Kaer Morhen', 'Fanáticos atacan la fortaleza. Mueren casi todos los brujos y se pierde buena parte del saber sobre las mutaciones.'),
    ev('brujos', 'c. 1210 (discutida)', 'libro', 1, 'Nace Geralt', 'Hijo de la druida Visenna, es entregado a Kaer Morhen. Sobrevive a mutaciones extra que le blanquean el pelo y le valen el apodo de Lobo Blanco.'),
    ev('saga', '1248', 'libro', 1, 'Geralt conoce a Yennefer', 'En Rinde, Geralt libera a un genio y, con su último deseo, ata su destino al de la hechicera.', 'El último deseo'),
    ev('saga', 'c. 1251', 'libro', 1, 'La Ley de la Sorpresa', 'En el banquete de Cintra, Geralt rompe la maldición de Duny, el caballero erizo, y como pago reclama lo que Duny tiene sin saberlo: el hijo que Pavetta lleva dentro.', 'El último deseo'),
    ev('saga', '1252', 'libro', 1, 'Nace Cirilla', 'Hija de Pavetta y Duny y nieta de la reina Calanthe, es la última heredera de la Sangre Antigua y la niña de la sorpresa de Geralt.'),
    ev('saga', 'c. 1262', 'libro', 0, 'Encuentro en Brokilon', 'Geralt encuentra a una Ciri de diez años en el bosque de las dríadas e intenta devolverla a Cintra sin aceptar su destino.', 'La espada del destino'),
    ev('saga', '1263', 'libro', 1, 'Primera Guerra contra Nilfgaard', 'Nilfgaard arrasa Cintra y Calanthe muere. El Norte detiene la invasión en la batalla de la colina de Sodden, gracias a sus hechiceros. Tras la masacre, Geralt y Ciri se reencuentran.', 'La espada del destino'),
    ev('saga', '1263–1265', 'libro', 0, 'Ciri en Kaer Morhen', 'Los brujos entrenan a Ciri con la espada. Después, Yennefer la instruye en magia en el templo de Melitele, en Ellander.', 'La sangre de los elfos'),
    ev('saga', '1267', 'libro', 1, 'El golpe de Thanedd', 'Vilgefortz traiciona al Capítulo de hechiceros y Geralt cae herido. Ciri huye por la Torre de la Gaviota al desierto de Korath. Nilfgaard invade Aedirn y Lyria: estalla la Segunda Guerra. Philippa Eilhart funda la Logia de Hechiceras.', 'Tiempo de odio'),
    ev('saga', '1267', 'juego', 0, 'La campaña de Meve', 'La reina de Lyria y Rivia resiste la invasión nilfgaardiana mientras recorre su reino perdido.', 'Thronebreaker'),
    ev('saga', '1267–1268', 'libro', 0, 'La compañía de Geralt', 'Con Jaskier, Milva, Cahir, Regis y Angoulême, Geralt viaja al sur para encontrar a Ciri, que mientras tanto sobrevive entre los bandidos Ratas.', 'Bautismo de fuego'),
    ev('saga', '1268', 'libro', 0, 'Ciri entre los Aen Elle', 'Ciri cruza a otro mundo, el de los elfos de Tir ná Lia, donde Eredin y Avallac\'h quieren su sangre. Escapa recorriendo mundos.', 'La dama del lago'),
    ev('saga', '1268', 'libro', 1, 'Batalla de Brenna y Paz de Cintra', 'La mayor batalla de la guerra frena a Nilfgaard. La paz firmada en Cintra redibuja el mapa del Norte.', 'La dama del lago'),
    ev('saga', '1268', 'libro', 1, 'El castillo de Stygga', 'Geralt y los suyos asaltan la guarida de Vilgefortz, que muere. Emhyr var Emreis, que resulta ser Duny, renuncia a Ciri y la deja marchar.', 'La dama del lago'),
    ev('saga', '1268', 'libro', 1, 'El pogromo de Rivia', 'Geralt cae herido por una horca. Yennefer muere intentando sanarlo y Ciri se los lleva en una barca a otro lugar, en un final abierto.', 'La dama del lago'),
    ev('juegos', '1270', 'juego', 1, 'The Witcher', 'Geralt reaparece sin memoria. La organización Salamandra roba los secretos de Kaer Morhen y él la persigue hasta Vizima, en plena guerra entre la Orden de la Rosa Llameante y los Scoia\'tael.'),
    ev('juegos', '1271', 'juego', 1, 'The Witcher 2: Assassins of Kings', 'Letho de Gulet asesina al rey Foltest y Geralt carga con la culpa. De Flotsam a la cumbre de Loc Muinne, destapa la conspiración y recupera sus recuerdos.'),
    ev('juegos', '1271–1272', 'juego', 0, 'Tercera Guerra contra Nilfgaard', 'Tras Loc Muinne, Emhyr invade el Norte. Temeria cae y Radovid de Redania emprende su caza de hechiceras.'),
    ev('juegos', '1272', 'juego', 1, 'The Witcher 3: Wild Hunt', 'Geralt y Yennefer buscan a Ciri, perseguida por la Cacería Salvaje, de Velen a Novigrado y Skellige. Vesemir muere en la batalla de Kaer Morhen y Eredin cae en Skellige. Ciri se enfrenta a la Escarcha Blanca y su destino depende del jugador.'),
    ev('juegos', '1272', 'juego', 0, 'Hearts of Stone', 'Geralt queda atrapado en el pacto entre el inmortal Olgierd von Everec y el misterioso Gaunter O\'Dimm.'),
    ev('juegos', 'c. 1275', 'juego', 0, 'Blood and Wine', 'En el ducado de Toussaint, Geralt persigue a la Bestia de Beauclair, reencuentra a Regis y, por fin, se retira a su viñedo, Corvo Bianco.')
];
