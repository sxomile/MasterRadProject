

CREATE TABLE Proizvodjac
(
    ProizvodjacId INT IDENTITY(1,1) PRIMARY KEY,
    Naziv VARCHAR(100) NOT NULL,
    SkraceniNaziv VARCHAR(50),
    Telefon VARCHAR(30),
    Email VARCHAR(100),
    WebSajt VARCHAR(200),
    GodinaOsnivanja INT,
    Delatnost VARCHAR(100),
    StatusAktivan BIT DEFAULT 1
);

CREATE TABLE Datum
(
    Od DATE PRIMARY KEY
);

CREATE TABLE Sediste
(
    ProizvodjacId INT NOT NULL,
    PttBroj VARCHAR(12) NOT NULL,
    Od DATE NOT NULL,

    PRIMARY KEY (ProizvodjacId, PttBroj, Od),

    FOREIGN KEY (ProizvodjacId)
        REFERENCES Proizvodjac(ProizvodjacId),

    FOREIGN KEY (PttBroj)
        REFERENCES Mesto(PttBroj),

    FOREIGN KEY (Od)
        REFERENCES Datum(Od)
);






