


CREATE TABLE Dobavljac
(
    Sifra INT PRIMARY KEY,
    Naziv VARCHAR(100) NOT NULL,
    Adresa VARCHAR(200),
    Vrsta VARCHAR(50),
    Mesto VARCHAR(100),

    Tip CHAR(1) NOT NULL,
    -- 'D' = domaci, 'S' = strani

    Drzava VARCHAR(100),

    CONSTRAINT CK_Dobavljac_Tip CHECK (Tip IN ('D', 'S')),

    CONSTRAINT CK_Dobavljac_Drzava CHECK
    (
        (Tip = 'D' AND Drzava IS NULL)
        OR
        (Tip = 'S' AND Drzava IS NOT NULL)
    )
);