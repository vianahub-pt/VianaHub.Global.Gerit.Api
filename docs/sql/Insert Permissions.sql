EXEC sp_set_session_context @key=N'IsSuperAdmin', @value=1;
TRUNCATE TABLE dbo.RolePermissions;

----------------------------------------------------------------------------------------------------------------
-- Admin
INSERT INTO dbo.RolePermissions (TenantId, RoleId, ResourceId, ActionId)
SELECT 1, 1, R.ResourceId, A.ActionId
FROM
(
    VALUES
    (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15),(16),(17),(18),(19),(20),
    (21),(22),(23),(24),(25),(26),(27),(28),(29),(30),(31),(32),(33),(34),(35),(36),(37),(38),(39),(40),
    (41),(42),(43),(44),(45),(46),(47),(48)
) AS R(ResourceId)
CROSS JOIN
(
    VALUES
    (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15),(16)
) AS A(ActionId)
WHERE NOT EXISTS
(
    SELECT 1
    FROM dbo.RolePermissions RP
    WHERE RP.TenantId = 1
      AND RP.RoleId = 1
      AND RP.ResourceId = R.ResourceId
      AND RP.ActionId = A.ActionId
);

----------------------------------------------------------------------------------------------------------------
-- BackOffice
INSERT INTO dbo.RolePermissions (TenantId, RoleId, ResourceId, ActionId)
SELECT 1, 2, R.ResourceId, A.ActionId
FROM
(
    VALUES
    (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15),(16),(17),(18),(19),(20),
    (21),(22),(23),(24),(25),(26),(27),(28),(29),(30),(31),(32),(33),(34),(35),(36),(37),(38),(39),(40),
    (41),(42),(43),(44),(45),(46),(47),(48)
) AS R(ResourceId)
CROSS JOIN
(
    VALUES
    (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15),(16)
) AS A(ActionId)
WHERE NOT EXISTS
(
    SELECT 1
    FROM dbo.RolePermissions RP
    WHERE RP.TenantId = 1
      AND RP.RoleId = 2
      AND RP.ResourceId = R.ResourceId
      AND RP.ActionId = A.ActionId
);

----------------------------------------------------------------------------------------------------------------
-- Manager
INSERT INTO dbo.RolePermissions (TenantId, RoleId, ResourceId, ActionId)
SELECT 1, 3, R.ResourceId, A.ActionId
FROM
(
    VALUES
    (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15),(16),(17),(18),(19),(20),
    (21),(22),(23),(24),(25),(26),(27),(28),(29),(30),(31),(32),(33),(34),(35),(36),(37),(38),(39),(40),
    (41),(42),(43),(44),(45),(46),(47),(48)
) AS R(ResourceId)
CROSS JOIN
(
    VALUES
    (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15),(16)
) AS A(ActionId)
WHERE NOT EXISTS
(
    SELECT 1
    FROM dbo.RolePermissions RP
    WHERE RP.TenantId = 1
      AND RP.RoleId = 3
      AND RP.ResourceId = R.ResourceId
      AND RP.ActionId = A.ActionId
);

----------------------------------------------------------------------------------------------------------------
-- Operator
INSERT INTO dbo.RolePermissions (TenantId, RoleId, ResourceId, ActionId)
SELECT 1, 4, R.ResourceId, A.ActionId
FROM
(
    VALUES
    (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15),(16),(17),(18),(19),(20),
    (21),(22),(23),(24),(25),(26),(27),(28),(29),(30),(31),(32),(33),(34),(35),(36),(37),(38),(39),(40),
    (41),(42),(43),(44),(45),(46),(47),(48)
) AS R(ResourceId)
CROSS JOIN
(
    VALUES
    (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15),(16)
) AS A(ActionId)
WHERE NOT EXISTS
(
    SELECT 1
    FROM dbo.RolePermissions RP
    WHERE RP.TenantId = 1
      AND RP.RoleId = 4
      AND RP.ResourceId = R.ResourceId
      AND RP.ActionId = A.ActionId
);

----------------------------------------------------------------------------------------------------------------
-- User
INSERT INTO dbo.RolePermissions (TenantId, RoleId, ResourceId, ActionId)
SELECT 1, 5, R.ResourceId, A.ActionId
FROM
(
    VALUES
    (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15),(16),(17),(18),(19),(20),
    (21),(22),(23),(24),(25),(26),(27),(28),(29),(30),(31),(32),(33),(34),(35),(36),(37),(38),(39),(40),
    (41),(42),(43),(44),(45),(46),(47),(48)
) AS R(ResourceId)
CROSS JOIN
(
    VALUES
    (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15),(16)
) AS A(ActionId)
WHERE NOT EXISTS
(
    SELECT 1
    FROM dbo.RolePermissions RP
    WHERE RP.TenantId = 1
      AND RP.RoleId = 5
      AND RP.ResourceId = R.ResourceId
      AND RP.ActionId = A.ActionId
);

