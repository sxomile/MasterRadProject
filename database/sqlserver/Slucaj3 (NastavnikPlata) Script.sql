

CREATE TABLE Nastavnik
(
	MaticniBroj VARCHAR(13) PRIMARY KEY NOT NULL,
	Ime VARCHAR(100),
	Prezime VARCHAR(100),

)

CREATE TABLE Plata
(
    MaticniBroj VARCHAR(13) NOT NULL,
    RedniBroj INT NOT NULL,
    DatumIsplate DATETIME,
    Iznos MONEY,

    CONSTRAINT PK_Plata PRIMARY KEY (MaticniBroj, RedniBroj),

    CONSTRAINT FK_Plata_Nastavnik
        FOREIGN KEY (MaticniBroj)
        REFERENCES Nastavnik(MaticniBroj)
        ON DELETE CASCADE
);





