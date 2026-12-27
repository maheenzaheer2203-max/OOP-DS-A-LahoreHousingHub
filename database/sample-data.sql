SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @lock int;
EXEC @lock = sp_getapplock @Resource = N'HousingHub.SampleCatalog', @LockMode = 'Exclusive',
    @LockOwner = 'Transaction', @LockTimeout = 10000;
IF @lock < 0 THROW 51003, 'Could not acquire the sample catalog lock.', 1;

DECLARE @owner int = (SELECT TOP (1) Id FROM dbo.Users WHERE Role = 'SuperAdmin' ORDER BY Id);
IF @owner IS NULL THROW 51002, 'Create the first administrator in the app before loading examples.', 1;

DECLARE @schemes TABLE (Ordinal int PRIMARY KEY, Name nvarchar(120));
INSERT @schemes VALUES
    (1,N'Demo Lahore Gardens'), (2,N'Demo Canal Park'), (3,N'Demo Ravi Meadows'),
    (4,N'Demo Orchard View'), (5,N'Demo Pine Residences'), (6,N'Demo Crescent Enclave'),
    (7,N'Demo Gulberg Commons'), (8,N'Demo Noor Valley');

INSERT dbo.Schemes(Name)
SELECT seed.Name FROM @schemes seed
WHERE NOT EXISTS (SELECT 1 FROM dbo.Schemes s WHERE s.Name=seed.Name);

INSERT dbo.Phases(SchemeId,Name)
SELECT s.Id, phases.Name FROM dbo.Schemes s JOIN @schemes seed ON s.Name=seed.Name
CROSS JOIN (VALUES (N'Phase 1'), (N'Phase 2')) phases(Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Phases p WHERE p.SchemeId=s.Id AND p.Name=phases.Name);

DECLARE @locations TABLE (Id int PRIMARY KEY, SchemeNumber int, PhaseNumber int, BlockNumber int);
INSERT dbo.Blocks(PhaseId,Name)
SELECT p.Id, blocks.Name
FROM dbo.Phases p JOIN dbo.Schemes s ON p.SchemeId=s.Id JOIN @schemes seed ON s.Name=seed.Name
CROSS JOIN (VALUES (N'Block A'), (N'Block B'), (N'Block C')) blocks(Name)
WHERE p.Name IN (N'Phase 1',N'Phase 2')
AND NOT EXISTS (SELECT 1 FROM dbo.Blocks b WHERE b.PhaseId=p.Id AND b.Name=blocks.Name);

INSERT @locations
SELECT b.Id, seed.Ordinal, CASE WHEN p.Name=N'Phase 1' THEN 1 ELSE 2 END,
    CASE b.Name WHEN N'Block A' THEN 1 WHEN N'Block B' THEN 2 ELSE 3 END
FROM dbo.Blocks b JOIN dbo.Phases p ON b.PhaseId=p.Id JOIN dbo.Schemes s ON p.SchemeId=s.Id
JOIN @schemes seed ON s.Name=seed.Name
WHERE p.Name IN (N'Phase 1',N'Phase 2') AND b.Name IN (N'Block A',N'Block B',N'Block C');

DECLARE @catalog TABLE (
    BlockId int, Position int, Title nvarchar(120), PropertyType nvarchar(80),
    SizeMarla decimal(12,2), Price decimal(18,2), Description nvarchar(1000),
    PRIMARY KEY(BlockId, Position)
);
INSERT @catalog
SELECT l.Id, types.Position,
    CONCAT(types.Title, N' ', l.SchemeNumber, l.PhaseNumber, l.BlockNumber, types.Position),
    types.PropertyType, types.SizeMarla,
    types.BasePrice + 250000 * l.SchemeNumber + 175000 * l.PhaseNumber + 125000 * l.BlockNumber,
    CONCAT(N'Fictional demo listing. ', types.Description)
FROM @locations l CROSS JOIN (VALUES
    (1,N'Corner residential plot',N'Residential Plot',5,4600000,N'Corner parcel with two street frontages and space for a side garden.'),
    (2,N'Parkside family home',N'House',8,17900000,N'Two-storey family home near a neighborhood park, with covered parking and a rooftop terrace.'),
    (3,N'Courtyard apartment',N'Apartment',4,8750000,N'Two-bedroom apartment overlooking an internal courtyard, with lift access.'),
    (4,N'Boulevard retail shop',N'Commercial',3,15900000,N'Ground-floor retail unit with glass frontage on the neighborhood boulevard.'),
    (5,N'Boulevard residential plot',N'Residential Plot',10,7900000,N'Wide frontage parcel with room for a generous driveway.'),
    (6,N'Contemporary townhouse',N'House',5,12500000,N'Compact three-bedroom layout with a covered entrance and a private rear courtyard.'),
    (7,N'Garden residential plot',N'Residential Plot',20,16700000,N'Deeper parcel on a quiet residential street, suitable for a larger garden.'),
    (8,N'Terrace family residence',N'House',10,25700000,N'Four-bedroom family residence with an upper terrace and two-car parking.')
) types(Position,Title,PropertyType,SizeMarla,BasePrice,Description);

INSERT dbo.Properties(OwnerId,BlockId,Title,PropertyType,SizeMarla,Price,Description)
SELECT @owner,c.BlockId,c.Title,c.PropertyType,c.SizeMarla,c.Price,c.Description FROM @catalog c
WHERE NOT EXISTS (SELECT 1 FROM dbo.Properties p WHERE p.BlockId=c.BlockId AND p.Title=c.Title);

INSERT dbo.Plans(PropertyId,Name,BasePrice,Charges,DownPayment,Installments,Frequency)
SELECT p.Id, N'Demo 24-month plan', p.Price, 0, ROUND(p.Price*0.25,2), 24, N'Monthly'
FROM @catalog c JOIN dbo.Properties p ON p.BlockId=c.BlockId AND p.Title=c.Title
WHERE c.Position IN (1,2,3,4) AND p.Description LIKE N'Fictional demo listing.%'
AND NOT EXISTS (SELECT 1 FROM dbo.Plans a WHERE a.PropertyId=p.Id AND a.Name=N'Demo 24-month plan');

INSERT dbo.Updates(BlockId,UpdateDate,Facilities,Possession,Source)
SELECT l.Id, updates.UpdateDate, updates.Facilities, updates.Possession, N'Fictional demo catalog'
FROM @locations l CROSS JOIN (VALUES
    (CONVERT(date,'20261102'),N'Internal road and drainage work underway.',N'Illustrative development stage'),
    (CONVERT(date,'20261203'),N'Parks, lighting, and roadside landscaping planned.',N'Illustrative development stage')
) updates(UpdateDate,Facilities,Possession)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Updates u WHERE u.BlockId=l.Id
    AND u.Source=N'Fictional demo catalog' AND u.UpdateDate=updates.UpdateDate);

COMMIT;
