-- =============================================
-- Appointment transfer deduplication index
-- Speeds up instance transfer preload and duplicate checks
-- =============================================

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Appointment_Instance_Dedup' AND object_id = OBJECT_ID('Appointment'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Appointment_Instance_Dedup]
    ON [dbo].[Appointment] ([InstanceId], [CollegeId], [CourseId], [CoursePartId], [SubjectId], [CategoryId])
    INCLUDE ([Id], [Status], [Code], [SerialNo])
    PRINT 'Created index: IX_Appointment_Instance_Dedup'
END
ELSE
BEGIN
    PRINT 'Index already exists: IX_Appointment_Instance_Dedup'
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Schedule_Instance_Dedup' AND object_id = OBJECT_ID('Schedule'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Schedule_Instance_Dedup]
    ON [dbo].[Schedule] ([InstanceId], [CollegeId], [CourseId], [CoursePartId], [CategoryId])
    INCLUDE ([Id], [Status], [Code], [SerialNo])
    PRINT 'Created index: IX_Schedule_Instance_Dedup'
END
ELSE
BEGIN
    PRINT 'Index already exists: IX_Schedule_Instance_Dedup'
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Remuneration_Instance_Dedup' AND object_id = OBJECT_ID('Remuneration'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Remuneration_Instance_Dedup]
    ON [dbo].[Remuneration] ([InstanceId], [CollegeId], [CourseId])
    INCLUDE ([Id], [Status], [Code], [SerialNo])
    PRINT 'Created index: IX_Remuneration_Instance_Dedup'
END
ELSE
BEGIN
    PRINT 'Index already exists: IX_Remuneration_Instance_Dedup'
END
GO
