

CREATE TABLE Proizvod
(
    Sifra INT PRIMARY KEY,
    Naziv VARCHAR(100) NOT NULL,
    Vrsta CHAR(1) NOT NULL, 
    -- D = deo, S = sklop
    CONSTRAINT CK_Proizvod_Vrsta CHECK (Vrsta IN ('D', 'S'))
);

CREATE TABLE Deo
(
    Sifra INT PRIMARY KEY,
    Tezina DECIMAL(10,2) NOT NULL,
    Cena DECIMAL(10,2) NOT NULL,

    CONSTRAINT FK_Deo_Proizvod
        FOREIGN KEY (Sifra) REFERENCES Proizvod(Sifra)
        ON DELETE CASCADE
);

CREATE TABLE Sklop
(
    Sifra INT PRIMARY KEY,

    CONSTRAINT FK_Sklop_Proizvod
        FOREIGN KEY (Sifra) REFERENCES Proizvod(Sifra)
        ON DELETE CASCADE
);

CREATE TABLE Sastavnica
(
    SklopSifra INT NOT NULL,
    ProizvodSifra INT NOT NULL,
    Kolicina INT NOT NULL CHECK (Kolicina > 0),

    PRIMARY KEY (SklopSifra, ProizvodSifra),

    CONSTRAINT FK_Sastavnica_Sklop
        FOREIGN KEY (SklopSifra) REFERENCES Sklop(Sifra),

    CONSTRAINT FK_Sastavnica_Proizvod
        FOREIGN KEY (ProizvodSifra) REFERENCES Proizvod(Sifra)
);




