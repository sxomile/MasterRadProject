

CREATE TABLE Zaposleni
(
    Sifra INT NOT NULL PRIMARY KEY,
    Ime NVARCHAR(100) NOT NULL,
    Prezime NVARCHAR(100) NOT NULL,

    NadredjeniSifra INT NOT NULL,

    CONSTRAINT FK_Zaposleni_Nadredjeni
        FOREIGN KEY (NadredjeniSifra)
        REFERENCES Zaposleni(Sifra)
);

