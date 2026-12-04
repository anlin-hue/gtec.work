-- 660_02 | Data only. Execute 660_01 first. This script creates DRAFTS, never posts inventory.
-- Source: 04_大園倉庫資材_期初開帳盤點_18筆回寫與現場確認(1).xlsx / 盤點清冊_開帳專用
-- OpeningDate is an explicit REVIEWABLE accounting parameter, not an asserted physical count date.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET ARITHABORT ON;
SET NUMERIC_ROUNDABORT OFF;
IF @@TRANCOUNT<>0 THROW 51661,N'Run 660_02 without an ambient transaction.',1;
DECLARE @OpeningDate date='20261027'; -- Review/change BEFORE first execution, then confirm in existing UI before Posting.
DECLARE @BatchCode nvarchar(80)=N'OB-DY-660-20261027';
DECLARE @Actor nvarchar(450)=N'660-DayuanOpening-04';
DECLARE @Now datetime2(7)=SYSUTCDATETIME();
DROP TABLE IF EXISTS #Source,#Category,#Unit,#Attribute,#Value,#Alias,#CategoryAttribute,#Assigned,#Match;
CREATE TABLE #Source(
 SourceNo int PRIMARY KEY,ExcelRow int NOT NULL,LocationCode nvarchar(150) COLLATE DATABASE_DEFAULT NOT NULL,
 BinCode nvarchar(80) COLLATE DATABASE_DEFAULT NULL,ProductKey int NOT NULL,SkuKey int NULL,
 ProductName nvarchar(200) COLLATE DATABASE_DEFAULT NOT NULL,BrandName nvarchar(150) COLLATE DATABASE_DEFAULT NULL,
 CategoryCode nvarchar(50) COLLATE DATABASE_DEFAULT NOT NULL,UnitCode nvarchar(20) COLLATE DATABASE_DEFAULT NOT NULL,
 Qty decimal(18,4) NOT NULL,ReviewReason nvarchar(500) COLLATE DATABASE_DEFAULT NULL,SourceDescription nvarchar(1000) COLLATE DATABASE_DEFAULT NOT NULL,
 ProductId int NULL,ProductSkuId int NULL,LocationId int NULL,BinId int NULL,UnitId int NULL);
INSERT #Source(SourceNo,ExcelRow,LocationCode,BinCode,ProductKey,SkuKey,ProductName,BrandName,CategoryCode,UnitCode,Qty,ReviewReason,SourceDescription) VALUES
(1,7,N'WH-DY-A-R01-L02',N'BIN-0003',1,1,N'ENT 管接頭',NULL,N'FIT-CONNECTOR',N'PCS',35,NULL,N'660-DY-04|Row=001|ExcelRow=7|原稿=A-R01.pdf P02|工程用語=ENT 6分管接|原規格=3/4吋|備註='),
(2,8,N'WH-DY-A-R01-L02',N'BIN-0004',1,2,N'ENT 管接頭',NULL,N'FIT-CONNECTOR',N'PCS',76,NULL,N'660-DY-04|Row=002|ExcelRow=8|原稿=A-R01.pdf P03|工程用語=ENT 4分管接|原規格=1/2吋|備註='),
(3,9,N'WH-DY-A-R01-L02',N'BIN-0005',1,3,N'ENT 管接頭',NULL,N'FIT-CONNECTOR',N'PCS',108,NULL,N'660-DY-04|Row=003|ExcelRow=9|原稿=A-R01.pdf P04|工程用語=ENT 1吋管接|原規格=1吋|備註='),
(4,10,N'WH-DY-A-R01-L02',N'BIN-0006',1,4,N'ENT 管接頭',NULL,N'FIT-CONNECTOR',N'PCS',59,NULL,N'660-DY-04|Row=004|ExcelRow=10|原稿=A-R01.pdf P05|工程用語=ENT 1.5吋管接|原規格=1.5吋|備註='),
(5,11,N'WH-DY-A-R01-L03',N'BIN-0007',2,5,N'ENT 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',9,NULL,N'660-DY-04|Row=005|ExcelRow=11|原稿=A-R01.pdf P06|工程用語=ENT 90°彎頭|原規格=1吋|備註='),
(6,12,N'WH-DY-A-R01-L03',N'BIN-0008',2,6,N'ENT 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',31,NULL,N'660-DY-04|Row=006|ExcelRow=12|原稿=A-R01.pdf P07|工程用語=ENT 90°彎頭|原規格=3/4吋|備註='),
(7,13,N'WH-DY-A-R01-L03',N'BIN-0008',3,7,N'ENT 45°彎頭',NULL,N'FIT-ELBOW',N'PCS',10,NULL,N'660-DY-04|Row=007|ExcelRow=13|原稿=A-R01.pdf P08|工程用語=ENT 45°彎頭|原規格=1吋|備註='),
(8,14,N'WH-DY-A-R01-L03',N'BIN-0009',2,5,N'ENT 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',14,NULL,N'660-DY-04|Row=008|ExcelRow=14|原稿=A-R01.pdf P09|工程用語=ENT 90°彎頭|原規格=1吋|備註='),
(9,15,N'WH-DY-A-R01-L03',N'BIN-0010',4,8,N'不鏽鋼 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',20,NULL,N'660-DY-04|Row=009|ExcelRow=15|原稿=A-R01.pdf P10|工程用語=白鐵 6分 90°彎頭|原規格=3/4吋|備註='),
(10,16,N'WH-DY-A-R01-L04',N'BIN-0011',3,9,N'ENT 45°彎頭',NULL,N'FIT-ELBOW',N'PCS',40,NULL,N'660-DY-04|Row=010|ExcelRow=16|原稿=A-R01.pdf P11|工程用語=ENT 45°彎頭|原規格=1.5吋|備註='),
(11,17,N'WH-DY-A-R01-L04',N'BIN-0012',2,10,N'ENT 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',40,NULL,N'660-DY-04|Row=011|ExcelRow=17|原稿=A-R01.pdf P12|工程用語=ENT 90°彎頭|原規格=1.5吋|備註='),
(12,18,N'WH-DY-A-R01-L04',N'BIN-0013',3,11,N'ENT 45°彎頭',NULL,N'FIT-ELBOW',N'PCS',150,NULL,N'660-DY-04|Row=012|ExcelRow=18|原稿=A-R01.pdf P13|工程用語=ENT 45°彎頭|原規格=3/4吋|備註='),
(13,19,N'WH-DY-A-R01-L04',N'BIN-0014',3,11,N'ENT 45°彎頭',NULL,N'FIT-ELBOW',N'PCS',112,NULL,N'660-DY-04|Row=013|ExcelRow=19|原稿=A-R01.pdf P14|工程用語=ENT 45°彎頭|原規格=3/4吋|備註='),
(14,20,N'WH-DY-A-R01-L05',N'BIN-0015',2,10,N'ENT 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',30,NULL,N'660-DY-04|Row=014|ExcelRow=20|原稿=A-R01.pdf P15|工程用語=ENT 90°彎頭|原規格=1.5吋|備註='),
(15,21,N'WH-DY-A-R01-L05',N'BIN-0016',2,10,N'ENT 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',30,NULL,N'660-DY-04|Row=015|ExcelRow=21|原稿=A-R01.pdf P16|工程用語=ENT 90°彎頭|原規格=1.5吋|備註='),
(16,22,N'WH-DY-A-R01-L05',N'BIN-0017',2,10,N'ENT 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',40,NULL,N'660-DY-04|Row=016|ExcelRow=22|原稿=A-R01.pdf P17|工程用語=ENT 90°彎頭|原規格=1.5吋|備註='),
(17,23,N'WH-DY-A-R01-L05',N'BIN-0018',3,9,N'ENT 45°彎頭',NULL,N'FIT-ELBOW',N'PCS',40,NULL,N'660-DY-04|Row=017|ExcelRow=23|原稿=A-R01.pdf P18|工程用語=ENT 45°彎頭|原規格=1.5吋|備註='),
(18,24,N'WH-DY-A-R01-L05',N'BIN-0019',2,10,N'ENT 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',30,NULL,N'660-DY-04|Row=018|ExcelRow=24|原稿=A-R01.pdf P19|工程用語=ENT 90°彎頭|原規格=1.5吋|備註='),
(19,25,N'WH-DY-A-R01-L05',N'BIN-0020',2,10,N'ENT 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',30,NULL,N'660-DY-04|Row=019|ExcelRow=25|原稿=A-R01.pdf P20|工程用語=ENT 90°彎頭|原規格=1.5吋|備註='),
(20,26,N'WH-DY-A-R01-L05',N'BIN-0021',2,10,N'ENT 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',20,NULL,N'660-DY-04|Row=020|ExcelRow=26|原稿=A-R01.pdf P21|工程用語=ENT 90°彎頭|原規格=1.5吋|備註='),
(21,27,N'WH-DY-A-R01-L05',N'BIN-0022',3,9,N'ENT 45°彎頭',NULL,N'FIT-ELBOW',N'PCS',20,NULL,N'660-DY-04|Row=021|ExcelRow=27|原稿=A-R01.pdf P22|工程用語=ENT 45°彎頭|原規格=1.5吋|備註='),
(22,28,N'WH-DY-A-R02-L02',N'BIN-0023',3,7,N'ENT 45°彎頭',NULL,N'FIT-ELBOW',N'PCS',29,NULL,N'660-DY-04|Row=022|ExcelRow=28|原稿=A-R02 P01|工程用語=ENT 45°彎頭|原規格=1吋|備註='),
(23,29,N'WH-DY-A-R02-L02',N'BIN-0024',5,12,N'葫蘆管束',NULL,N'SUP-CLAMP',N'PCS',38,NULL,N'660-DY-04|Row=023|ExcelRow=29|原稿=A-R02 P02|工程用語=葫蘆吊|原規格=4吋|備註='),
(24,30,N'WH-DY-A-R02-L02',N'BIN-0025',2,5,N'ENT 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',28,NULL,N'660-DY-04|Row=024|ExcelRow=30|原稿=A-R02 P03|工程用語=ENT 90°彎頭|原規格=1吋|備註='),
(25,31,N'WH-DY-A-R02-L03',N'BIN-0026',6,13,N'絕緣型管口護線套',NULL,N'ELEC-BUSH',N'PCS',52,NULL,N'660-DY-04|Row=025|ExcelRow=31|原稿=A-R02 P04|工程用語=RSG 管保護蓋|原規格=1-1/4吋|備註=原稿規格為1.2吋，已正規化為1-1/4吋。'),
(26,32,N'WH-DY-A-R02-L03',N'BIN-0026',7,14,N'外牙護口',NULL,N'ELEC-BUSH',N'PCS',16,N'正式品名「外牙護口」是否需改為更正式名稱',N'660-DY-04|Row=026|ExcelRow=32|原稿=A-R02 P05|工程用語=外牙護口|原規格=1-1/4吋|備註=原稿規格為1.2吋，已正規化為1-1/4吋；正式品名暫保留「外牙護口」，請現場確認。|現場待確認=正式品名「外牙護口」是否需改為更正式名稱'),
(27,33,N'WH-DY-A-R02-L04',N'BIN-0027',1,15,N'ENT 管接頭',NULL,N'FIT-CONNECTOR',N'PCS',54,NULL,N'660-DY-04|Row=027|ExcelRow=33|原稿=A-R02 P06|工程用語=ENT 管接|原規格=2.5吋|備註='),
(28,34,N'WH-DY-A-R02-L04',N'BIN-0028',1,3,N'ENT 管接頭',NULL,N'FIT-CONNECTOR',N'PCS',233,NULL,N'660-DY-04|Row=028|ExcelRow=34|原稿=A-R02 P07|工程用語=ENT 管接|原規格=1吋|備註='),
(29,35,N'WH-DY-A-R02-L04',N'BIN-0029',5,16,N'葫蘆管束',NULL,N'SUP-CLAMP',N'PCS',332,NULL,N'660-DY-04|Row=029|ExcelRow=35|原稿=A-R02 P08|工程用語=葫蘆吊|原規格=3/4吋|備註='),
(30,36,N'WH-DY-A-R02-L05',N'BIN-0030',1,17,N'ENT 管接頭',NULL,N'FIT-CONNECTOR',N'PCS',10,NULL,N'660-DY-04|Row=030|ExcelRow=36|原稿=A-R02 P09|工程用語=ENT 管接|原規格=5吋|備註='),
(31,37,N'WH-DY-A-R02-L05',N'BIN-0030',1,18,N'ENT 管接頭',NULL,N'FIT-CONNECTOR',N'PCS',13,NULL,N'660-DY-04|Row=031|ExcelRow=37|原稿=A-R02 P09|工程用語=ENT 管接|原規格=4吋|備註='),
(32,38,N'WH-DY-A-R02-L05',N'BIN-0031',1,19,N'ENT 管接頭',NULL,N'FIT-CONNECTOR',N'PCS',55,NULL,N'660-DY-04|Row=032|ExcelRow=38|原稿=A-R02 P10|工程用語=ENT 管接|原規格=3吋|備註='),
(33,39,N'WH-DY-A-R03-L01',N'BIN-0032',5,20,N'葫蘆管束',NULL,N'SUP-CLAMP',N'PCS',250,NULL,N'660-DY-04|Row=033|ExcelRow=39|原稿=A-R03 P01|工程用語=葫蘆吊|原規格=1.5吋|備註='),
(34,40,N'WH-DY-A-R03-L01',N'BIN-0033',8,21,N'ENT 盒接頭（螺絲式）',NULL,N'FIT-CONNECTOR',N'PCS',28,NULL,N'660-DY-04|Row=034|ExcelRow=40|原稿=A-R03 P02|工程用語=ENT 螺絲式盒接|原規格=2吋|備註='),
(35,41,N'WH-DY-A-R03-L01',N'BIN-0034',9,22,N'雙外牙接頭',NULL,N'FIT-CONNECTOR',N'PCS',10,NULL,N'660-DY-04|Row=035|ExcelRow=41|原稿=A-R03 P03|工程用語=立布 (Nipple)|原規格=4吋|備註='),
(36,42,N'WH-DY-A-R03-L01',N'BIN-0034',9,23,N'雙外牙接頭',NULL,N'FIT-CONNECTOR',N'PCS',3,NULL,N'660-DY-04|Row=036|ExcelRow=42|原稿=A-R03 P03|工程用語=立布 (Nipple)|原規格=5吋|備註='),
(37,43,N'WH-DY-A-R03-L02',N'BIN-0035',5,24,N'葫蘆管束',NULL,N'SUP-CLAMP',N'PCS',180,NULL,N'660-DY-04|Row=037|ExcelRow=43|原稿=A-R03 P04|工程用語=葫蘆吊|原規格=1吋|備註='),
(38,44,N'WH-DY-A-R03-L02',N'BIN-0036',1,3,N'ENT 管接頭',NULL,N'FIT-CONNECTOR',N'PCS',134,NULL,N'660-DY-04|Row=038|ExcelRow=44|原稿=A-R03 P05|工程用語=ENT 管接|原規格=1吋|備註='),
(39,45,N'WH-DY-A-R03-L02',N'BIN-0037',1,1,N'ENT 管接頭',NULL,N'FIT-CONNECTOR',N'PCS',175,NULL,N'660-DY-04|Row=039|ExcelRow=45|原稿=A-R03 P06|工程用語=ENT 管接|原規格=3/4吋|備註='),
(40,46,N'WH-DY-A-R03-L02',N'BIN-0037',1,3,N'ENT 管接頭',NULL,N'FIT-CONNECTOR',N'PCS',112,NULL,N'660-DY-04|Row=040|ExcelRow=46|原稿=A-R03 P06|工程用語=ENT 管接|原規格=1吋|備註='),
(41,47,N'WH-DY-A-R03-L02',N'BIN-0038',5,16,N'葫蘆管束',NULL,N'SUP-CLAMP',N'PCS',108,NULL,N'660-DY-04|Row=041|ExcelRow=47|原稿=A-R03 P07|工程用語=葫蘆吊|原規格=3/4吋|備註='),
(42,48,N'WH-DY-A-R03-L02',N'BIN-0038',5,25,N'葫蘆管束',NULL,N'SUP-CLAMP',N'PCS',28,NULL,N'660-DY-04|Row=042|ExcelRow=48|原稿=A-R03 P07|工程用語=葫蘆吊|原規格=2吋|備註='),
(43,49,N'WH-DY-A-R03-L03',N'BIN-0039',10,26,N'塞頭',NULL,N'FIT-CONNECTOR',N'PCS',98,NULL,N'660-DY-04|Row=043|ExcelRow=49|原稿=A-R03 P08|工程用語=塞頭|原規格=1吋|備註='),
(44,50,N'WH-DY-A-R03-L03',N'BIN-0040',11,27,N'RSG 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',2,N'品名「RSG 90°彎頭」是否為正式名稱',N'660-DY-04|Row=044|ExcelRow=50|原稿=A-R03 P09|工程用語=RSG 90°彎頭|原規格=1-1/4吋|備註=原稿規格為1.2吋，已正規化為1-1/4吋；品名「RSG 90°彎頭」請現場確認。|現場待確認=品名「RSG 90°彎頭」是否為正式名稱'),
(45,51,N'WH-DY-A-R03-L03',N'BIN-0041',11,28,N'RSG 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',57,NULL,N'660-DY-04|Row=045|ExcelRow=51|原稿=A-R03 P10|工程用語=RSG 90°彎頭|原規格=1吋|備註='),
(46,52,N'WH-DY-A-R03-L03',N'BIN-0042',12,29,N'RSG 45°彎頭',NULL,N'FIT-ELBOW',N'PCS',47,NULL,N'660-DY-04|Row=046|ExcelRow=52|原稿=A-R03 P11|工程用語=RSG 45°彎頭|原規格=1吋|備註='),
(47,53,N'WH-DY-A-R03-L04',N'BIN-0043',13,30,N'萬向吊架上部',NULL,N'SUP-HANGER',N'PCS',100,NULL,N'660-DY-04|Row=047|ExcelRow=53|原稿=A-R03 P12|工程用語=萬向吊架上部|原規格=4.5cm|備註=原稿記錄 4.5cm，推測標準規格可能為 42mm，待實物確認'),
(48,54,N'WH-DY-A-R03-L04',N'BIN-0044',13,30,N'萬向吊架上部',NULL,N'SUP-HANGER',N'PCS',130,NULL,N'660-DY-04|Row=048|ExcelRow=54|原稿=A-R03 P13|工程用語=萬向吊架上部|原規格=4.5cm|備註=原稿記錄 4.5cm，推測標準規格可能為 42mm，待實物確認'),
(49,55,N'WH-DY-A-R03-L04',N'BIN-0045',13,31,N'萬向吊架上部',NULL,N'SUP-HANGER',N'PCS',57,NULL,N'660-DY-04|Row=049|ExcelRow=55|原稿=A-R03 P14|工程用語=萬向吊架上部|原規格=2.5cm|備註=原稿記錄 2.5cm，推測標準規格可能為 25mm，待實物確認'),
(50,56,N'WH-DY-A-R03-L04',N'BIN-0045',14,32,N'萬向吊架下部',NULL,N'SUP-HANGER',N'PCS',30,N'萬向吊架下部是否確實沒有其他型式／尺寸規格',N'660-DY-04|Row=050|ExcelRow=56|原稿=A-R03 P15|工程用語=萬向吊架下部|原規格=|備註=目前確認「萬向吊架下部」沒有規格；仍請工程師確認是否確實無其他型式／尺寸差異。|現場待確認=萬向吊架下部是否確實沒有其他型式／尺寸規格'),
(51,57,N'WH-DY-A-R03-L04',N'BIN-0046',15,33,N'防爆接線盒（三通）',NULL,N'ELEC-BOX',N'PCS',16,NULL,N'660-DY-04|Row=051|ExcelRow=57|原稿=A-R03 P16|工程用語=防爆盒 三通|原規格=1吋|備註=原稿工程用語為防爆盒；此筆為三通型式'),
(52,58,N'WH-DY-A-R03-L04',N'BIN-0046',16,34,N'防爆接線盒（四通）',NULL,N'ELEC-BOX',N'PCS',3,NULL,N'660-DY-04|Row=052|ExcelRow=58|原稿=A-R03 P16|工程用語=防爆盒 四通|原規格=1吋|備註=原稿工程用語為防爆盒；此筆為四通型式'),
(53,59,N'WH-DY-A-R03-L04',N'BIN-0046',17,35,N'LB 型防爆穿線盒',NULL,N'ELEC-BOX',N'PCS',8,NULL,N'660-DY-04|Row=053|ExcelRow=59|原稿=A-R03 P16|工程用語=LB 型防爆穿線盒|原規格=1吋|備註='),
(54,60,N'WH-DY-A-R03-L04',N'BIN-0046',17,36,N'LB 型防爆穿線盒',NULL,N'ELEC-BOX',N'PCS',2,NULL,N'660-DY-04|Row=054|ExcelRow=60|原稿=A-R03 P16|工程用語=LB 型防爆穿線盒|原規格=3/4吋|備註='),
(55,61,N'WH-DY-A-R03-L05',N'BIN-0047',18,37,N'防爆接線盒（雙開）',NULL,N'ELEC-BOX',N'PCS',45,NULL,N'660-DY-04|Row=055|ExcelRow=61|原稿=A-R03 P17|工程用語=防爆盒 雙開|原規格=1吋|備註=原稿工程用語為防爆盒；此筆為雙開型式'),
(56,62,N'WH-DY-A-R03-L05',N'BIN-0048',19,38,N'RSG 小S彎',NULL,N'FIT-ELBOW',N'PCS',190,NULL,N'660-DY-04|Row=056|ExcelRow=62|原稿=A-R03 P18|工程用語=RSG 小S|原規格=1吋|備註=S 型 RSG 彎管，用於小幅度偏移／繞障礙'),
(57,63,N'WH-DY-A-R03-L05',N'BIN-0049',20,39,N'ENT 盒接頭',NULL,N'FIT-CONNECTOR',N'PCS',4,NULL,N'660-DY-04|Row=057|ExcelRow=63|原稿=A-R03 P19|工程用語=ENT 盒接|原規格=5吋|備註='),
(58,64,N'WH-DY-A-R03-L05',N'BIN-0049',20,40,N'ENT 盒接頭',NULL,N'FIT-CONNECTOR',N'PCS',12,NULL,N'660-DY-04|Row=058|ExcelRow=64|原稿=A-R03 P19|工程用語=ENT 盒接|原規格=3吋|備註='),
(59,65,N'WH-DY-A-R03-L05',NULL,21,41,N'橘色45°彎頭',NULL,N'FIT-ELBOW',N'PCS',1,NULL,N'660-DY-04|Row=059|ExcelRow=65|原稿=A-R03 P19|工程用語=PVC 橘管 45°彎頭|原規格=10吋|備註='),
(60,66,N'WH-DY-A-R03-L05',NULL,21,42,N'橘色45°彎頭',NULL,N'FIT-ELBOW',N'PCS',1,NULL,N'660-DY-04|Row=060|ExcelRow=66|原稿=A-R03 P19|工程用語=PVC 橘管 45°彎頭|原規格=12吋|備註='),
(61,67,N'WH-DY-A-R04-L01',N'BIN-0050',22,43,N'PVC 塞頭',NULL,N'FIT-CONNECTOR',N'PCS',85,NULL,N'660-DY-04|Row=061|ExcelRow=67|原稿=A-R04 P01|工程用語=PVC 末端塞頭|原規格=2吋|備註=顏色未確認，不確定是否為橘色'),
(62,68,N'WH-DY-A-R04-L01',N'BIN-0051',23,44,N'PVC 管接頭',NULL,N'FIT-CONNECTOR',N'PCS',238,N'確認實際顏色；顏色需作為SKU Attribute',N'660-DY-04|Row=062|ExcelRow=68|原稿=A-R04 P02|工程用語=PVC 管接|原規格=1-1/4吋|備註=原稿規格為1.2吋，已正規化為1-1/4吋；顏色不推定橘色，顏色應作為SKU Attribute，請現場確認實際顏色。|現場待確認=確認實際顏色；顏色需作為SKU Attribute'),
(63,69,N'WH-DY-A-R04-L01',N'BIN-0052',24,45,N'PVC 45°彎頭',NULL,N'FIT-ELBOW',N'PCS',129,NULL,N'660-DY-04|Row=063|ExcelRow=69|原稿=A-R04 P03|工程用語=PVC 45°彎頭|原規格=1.5吋|備註=顏色未確認，不確定是否為橘色'),
(64,70,N'WH-DY-A-R04-L02',N'BIN-0053',25,46,N'PVC 塑膠彎頭',NULL,N'FIT-ELBOW',N'PCS',238,NULL,N'660-DY-04|Row=064|ExcelRow=70|原稿=A-R04 P04|工程用語=PVC 模板塑膠彎頭|原規格=3/4吋|備註=原稿規格為6分；顏色未確認，不確定是否為橘色'),
(65,71,N'WH-DY-A-R04-L02',NULL,26,47,N'PVC 橘色清潔蓋',N'南亞',N'FIT-CONNECTOR',N'PCS',2,NULL,N'660-DY-04|Row=065|ExcelRow=71|原稿=A-R04 P05|工程用語=橘色清潔蓋|原規格=8吋|備註='),
(66,72,N'WH-DY-A-R04-L02',NULL,27,48,N'PVC 橘色90°彎頭',N'南亞',N'FIT-ELBOW',N'PCS',2,NULL,N'660-DY-04|Row=066|ExcelRow=72|原稿=A-R04 P06|工程用語=90°彎頭|原規格=6吋|備註='),
(67,73,N'WH-DY-A-R04-L02',NULL,27,49,N'PVC 橘色90°彎頭',N'南亞',N'FIT-ELBOW',N'PCS',7,NULL,N'660-DY-04|Row=067|ExcelRow=73|原稿=A-R04 P06|工程用語=90°彎頭|原規格=8吋|備註='),
(68,74,N'WH-DY-A-R04-L03',NULL,28,50,N'PVC 橘色直通接頭',N'南亞',N'FIT-CONNECTOR',N'PCS',4,NULL,N'660-DY-04|Row=068|ExcelRow=74|原稿=A-R04 P07|工程用語=管接|原規格=6吋|備註='),
(69,75,N'WH-DY-A-R04-L03',NULL,28,51,N'PVC 橘色直通接頭',N'南亞',N'FIT-CONNECTOR',N'PCS',1,NULL,N'660-DY-04|Row=069|ExcelRow=75|原稿=A-R04 P07|工程用語=管接|原規格=8吋|備註='),
(70,76,N'WH-DY-A-R04-L03',NULL,28,52,N'PVC 橘色直通接頭',N'南亞',N'FIT-CONNECTOR',N'PCS',2,NULL,N'660-DY-04|Row=070|ExcelRow=76|原稿=A-R04 P07|工程用語=管接|原規格=10吋|備註='),
(71,77,N'WH-DY-A-R04-L03',NULL,28,53,N'PVC 橘色直通接頭',N'南亞',N'FIT-CONNECTOR',N'PCS',7,NULL,N'660-DY-04|Row=071|ExcelRow=77|原稿=A-R04 P07|工程用語=管接|原規格=12吋|備註='),
(72,78,N'WH-DY-A-R04-L03',NULL,29,54,N'PVC 橘色45°彎頭',N'南亞',N'FIT-ELBOW',N'PCS',2,NULL,N'660-DY-04|Row=072|ExcelRow=78|原稿=A-R04 P08|工程用語=45°彎頭|原規格=5吋|備註='),
(73,79,N'WH-DY-A-R04-L03',NULL,29,55,N'PVC 橘色45°彎頭',N'南亞',N'FIT-ELBOW',N'PCS',1,NULL,N'660-DY-04|Row=073|ExcelRow=79|原稿=A-R04 P08|工程用語=45°彎頭|原規格=8吋|備註='),
(74,80,N'WH-DY-A-R04-L03',NULL,29,56,N'PVC 橘色45°彎頭',N'南亞',N'FIT-ELBOW',N'PCS',1,NULL,N'660-DY-04|Row=074|ExcelRow=80|原稿=A-R04 P08|工程用語=45°彎頭|原規格=2吋|備註='),
(75,81,N'WH-DY-A-R04-L03',NULL,29,57,N'PVC 橘色45°彎頭',N'南亞',N'FIT-ELBOW',N'PCS',1,NULL,N'660-DY-04|Row=075|ExcelRow=81|原稿=A-R04 P08|工程用語=45°彎頭|原規格=3吋|備註='),
(76,82,N'WH-DY-A-R04-L03',NULL,30,58,N'PVC 橘色排斜T',N'南亞',N'FIT-TEE',N'PCS',2,NULL,N'660-DY-04|Row=076|ExcelRow=82|原稿=A-R04 P09|工程用語=斜T|原規格=6吋×4吋|備註='),
(77,83,N'WH-DY-A-R04-L03',NULL,30,59,N'PVC 橘色排斜T',N'南亞',N'FIT-TEE',N'PCS',5,NULL,N'660-DY-04|Row=077|ExcelRow=83|原稿=A-R04 P09|工程用語=斜T|原規格=6吋×2吋|備註='),
(78,84,N'WH-DY-A-R04-L03',NULL,31,60,N'PVC 橘色正T',N'南亞',N'FIT-TEE',N'PCS',1,NULL,N'660-DY-04|Row=078|ExcelRow=84|原稿=A-R04 P10|工程用語=正T|原規格=6吋×4吋|備註='),
(79,85,N'WH-DY-A-R04-L04',NULL,30,61,N'PVC 橘色排斜T',N'南亞',N'FIT-TEE',N'PCS',5,NULL,N'660-DY-04|Row=079|ExcelRow=85|原稿=A-R04 P11|工程用語=斜T|原規格=6吋×6吋|備註='),
(80,86,N'WH-DY-A-R04-L04',NULL,30,62,N'PVC 橘色排斜T',N'南亞',N'FIT-TEE',N'PCS',4,NULL,N'660-DY-04|Row=080|ExcelRow=86|原稿=A-R04 P11|工程用語=斜T|原規格=8吋×4吋|備註='),
(81,87,N'WH-DY-A-R04-L04',NULL,32,63,N'PVC 橘色45°清潔口',N'南亞',N'FIT-CONNECTOR',N'PCS',8,NULL,N'660-DY-04|Row=081|ExcelRow=87|原稿=A-R04 P12|工程用語=45°清潔口|原規格=2吋|備註='),
(82,88,N'WH-DY-A-R04-L05',NULL,30,62,N'PVC 橘色排斜T',N'南亞',N'FIT-TEE',N'PCS',2,NULL,N'660-DY-04|Row=082|ExcelRow=88|原稿=A-R04 P13|工程用語=斜T|原規格=8吋×4吋|備註='),
(83,89,N'WH-DY-A-R04-L05',NULL,30,64,N'PVC 橘色排斜T',N'南亞',N'FIT-TEE',N'PCS',2,NULL,N'660-DY-04|Row=083|ExcelRow=89|原稿=A-R04 P13|工程用語=斜T|原規格=8吋×5吋|備註='),
(84,90,N'WH-DY-A-R04-L05',NULL,30,65,N'PVC 橘色排斜T',N'南亞',N'FIT-TEE',N'PCS',3,NULL,N'660-DY-04|Row=084|ExcelRow=90|原稿=A-R04 P13|工程用語=斜T|原規格=8吋×8吋|備註='),
(85,91,N'WH-DY-A-R04-L05',NULL,30,66,N'PVC 橘色排斜T',N'南亞',N'FIT-TEE',N'PCS',1,NULL,N'660-DY-04|Row=085|ExcelRow=91|原稿=A-R04 P13|工程用語=斜T|原規格=12吋×5吋|備註='),
(86,92,N'WH-DY-A-R05-L01',N'BIN-0054',33,67,N'PVC 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',26,NULL,N'660-DY-04|Row=086|ExcelRow=92|原稿=A-R05 P01|工程用語=PVC 90°彎頭|原規格=1吋|備註=顏色未確認；非橘色排水管件系列'),
(87,93,N'WH-DY-A-R05-L01',N'BIN-0055',33,68,N'PVC 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',21,NULL,N'660-DY-04|Row=087|ExcelRow=93|原稿=A-R05 P02|工程用語=PVC 90°彎頭|原規格=1.5吋|備註=顏色未確認；非橘色排水管件系列'),
(88,94,N'WH-DY-A-R05-L01',N'BIN-0056',33,68,N'PVC 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',29,NULL,N'660-DY-04|Row=088|ExcelRow=94|原稿=A-R05 P03|工程用語=PVC 90°彎頭|原規格=1.5吋|備註=顏色未確認；非橘色排水管件系列'),
(89,95,N'WH-DY-A-R05-L02',N'BIN-0057',34,69,N'PVC 大小頭',NULL,N'FIT-REDUCER',N'PCS',11,NULL,N'660-DY-04|Row=089|ExcelRow=95|原稿=A-R05 P04|工程用語=PVC 大小頭|原規格=2吋×1.5吋|備註='),
(90,96,N'WH-DY-A-R05-L02',N'BIN-0057',34,70,N'PVC 大小頭',NULL,N'FIT-REDUCER',N'PCS',43,NULL,N'660-DY-04|Row=090|ExcelRow=96|原稿=A-R05 P04|工程用語=PVC 大小頭|原規格=2吋×1吋|備註='),
(91,97,N'WH-DY-A-R05-L02',N'BIN-0058',33,67,N'PVC 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',80,NULL,N'660-DY-04|Row=091|ExcelRow=97|原稿=A-R05 P05|工程用語=PVC 90°彎頭|原規格=1吋|備註='),
(92,98,N'WH-DY-A-R05-L02',N'BIN-0058',23,71,N'PVC 管接頭',NULL,N'FIT-CONNECTOR',N'PCS',77,NULL,N'660-DY-04|Row=092|ExcelRow=98|原稿=A-R05 P06|工程用語=PVC 管接|原規格=3/4吋|備註=原稿規格為6分；與前頁 PVC 90°彎頭放置於同一 BIN'),
(93,99,N'WH-DY-A-R05-L02',N'BIN-0059',35,72,N'PVC 正T',NULL,N'FIT-TEE',N'PCS',255,NULL,N'660-DY-04|Row=093|ExcelRow=99|原稿=A-R05 P07|工程用語=PVC 三通|原規格=1吋×3/4吋×1吋|備註=規格尺寸順序：主管入口 × 支管 × 主管出口'),
(94,100,N'WH-DY-A-R05-L02',N'BIN-0059',35,73,N'PVC 正T',NULL,N'FIT-TEE',N'PCS',12,NULL,N'660-DY-04|Row=094|ExcelRow=100|原稿=A-R05 P07|工程用語=PVC 三通|原規格=2吋×1吋×1吋|備註=規格尺寸順序：主管入口 × 支管 × 主管出口'),
(95,101,N'WH-DY-A-R05-L03',N'BIN-0060',36,74,N'鑄鐵45°彎頭',NULL,N'FIT-ELBOW',N'PCS',13,NULL,N'660-DY-04|Row=095|ExcelRow=101|原稿=A-R05 P08|工程用語=鑄鐵45°彎頭|原規格=3吋|備註='),
(96,102,N'WH-DY-A-R05-L03',NULL,37,75,N'不鏽鋼45°彎頭',NULL,N'FIT-ELBOW',N'PCS',8,NULL,N'660-DY-04|Row=096|ExcelRow=102|原稿=A-R05 P09|工程用語=白鐵45°彎頭|原規格=2.5吋|備註='),
(97,103,N'WH-DY-A-R05-L03',NULL,37,76,N'不鏽鋼45°彎頭',NULL,N'FIT-ELBOW',N'PCS',6,NULL,N'660-DY-04|Row=097|ExcelRow=103|原稿=A-R05 P09|工程用語=白鐵45°彎頭|原規格=3吋|備註='),
(98,104,N'WH-DY-A-R05-L03',NULL,37,77,N'不鏽鋼45°彎頭',NULL,N'FIT-ELBOW',N'PCS',1,NULL,N'660-DY-04|Row=098|ExcelRow=104|原稿=A-R05 P09|工程用語=白鐵45°彎頭|原規格=1.5吋|備註='),
(99,105,N'WH-DY-A-R05-L03',NULL,37,78,N'不鏽鋼45°彎頭',NULL,N'FIT-ELBOW',N'PCS',1,NULL,N'660-DY-04|Row=099|ExcelRow=105|原稿=A-R05 P10|工程用語=白鐵45°彎頭|原規格=5吋|備註='),
(100,106,N'WH-DY-A-R05-L03',NULL,38,79,N'不鏽鋼大小頭',NULL,N'FIT-REDUCER',N'PCS',2,NULL,N'660-DY-04|Row=100|ExcelRow=106|原稿=A-R05 P11|工程用語=白鐵大小頭|原規格=4吋×3吋|備註=原稿品名：白鐵大小頭管接'),
(101,107,N'WH-DY-A-R05-L03',NULL,39,80,N'不鏽鋼三通',NULL,N'FIT-TEE',N'PCS',5,NULL,N'660-DY-04|Row=101|ExcelRow=107|原稿=A-R05 P12|工程用語=白鐵三通|原規格=2.5吋|備註='),
(102,108,N'WH-DY-A-R05-L03',NULL,39,81,N'不鏽鋼三通',NULL,N'FIT-TEE',N'PCS',1,NULL,N'660-DY-04|Row=102|ExcelRow=108|原稿=A-R05 P12|工程用語=白鐵三通|原規格=3吋|備註='),
(103,109,N'WH-DY-A-R05-L03',NULL,39,82,N'不鏽鋼三通',NULL,N'FIT-TEE',N'PCS',3,NULL,N'660-DY-04|Row=103|ExcelRow=109|原稿=A-R05 P12|工程用語=白鐵三通|原規格=2.5吋×3/4吋|備註='),
(104,110,N'WH-DY-A-R05-L03',NULL,39,83,N'不鏽鋼三通',NULL,N'FIT-TEE',N'PCS',2,NULL,N'660-DY-04|Row=104|ExcelRow=110|原稿=A-R05 P12|工程用語=白鐵三通|原規格=3吋×3/4吋|備註='),
(105,111,N'WH-DY-A-R05-L03',NULL,39,84,N'不鏽鋼三通',NULL,N'FIT-TEE',N'PCS',3,NULL,N'660-DY-04|Row=105|ExcelRow=111|原稿=A-R05 P12|工程用語=白鐵三通|原規格=3吋×2吋|備註='),
(106,112,N'WH-DY-A-R05-L03',NULL,38,85,N'不鏽鋼大小頭',NULL,N'FIT-REDUCER',N'PCS',1,NULL,N'660-DY-04|Row=106|ExcelRow=112|原稿=A-R05 P12|工程用語=白鐵大小頭|原規格=2.5吋×1.5吋|備註='),
(107,113,N'WH-DY-A-R05-L03',NULL,38,86,N'不鏽鋼大小頭',NULL,N'FIT-REDUCER',N'PCS',1,NULL,N'660-DY-04|Row=107|ExcelRow=113|原稿=A-R05 P12|工程用語=白鐵大小頭|原規格=2吋×1吋|備註='),
(108,114,N'WH-DY-A-R05-L03',NULL,38,87,N'不鏽鋼大小頭',NULL,N'FIT-REDUCER',N'PCS',1,NULL,N'660-DY-04|Row=108|ExcelRow=114|原稿=A-R05 P12|工程用語=白鐵大小頭|原規格=1吋×1/2吋|備註=原稿規格為1吋×4分'),
(109,115,N'WH-DY-A-R05-L04',N'BIN-0061',36,88,N'鑄鐵45°彎頭',NULL,N'FIT-ELBOW',N'PCS',3,NULL,N'660-DY-04|Row=109|ExcelRow=115|原稿=A-R05 P13|工程用語=鑄鐵45°彎頭|原規格=2.5吋|備註='),
(110,116,N'WH-DY-A-R05-L04',N'BIN-0061',36,74,N'鑄鐵45°彎頭',NULL,N'FIT-ELBOW',N'PCS',2,NULL,N'660-DY-04|Row=110|ExcelRow=116|原稿=A-R05 P13|工程用語=鑄鐵45°彎頭|原規格=3吋|備註='),
(111,117,N'WH-DY-A-R05-L04',N'BIN-0061',36,89,N'鑄鐵45°彎頭',NULL,N'FIT-ELBOW',N'PCS',20,NULL,N'660-DY-04|Row=111|ExcelRow=117|原稿=A-R05 P13|工程用語=鑄鐵45°彎頭|原規格=2吋|備註='),
(112,118,N'WH-DY-A-R05-L04',NULL,40,90,N'鑄鐵大小頭',NULL,N'FIT-REDUCER',N'PCS',12,NULL,N'660-DY-04|Row=112|ExcelRow=118|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=4吋×2吋|備註='),
(113,119,N'WH-DY-A-R05-L04',NULL,40,91,N'鑄鐵大小頭',NULL,N'FIT-REDUCER',N'PCS',3,NULL,N'660-DY-04|Row=113|ExcelRow=119|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=4吋×2.5吋|備註='),
(114,120,N'WH-DY-A-R05-L04',NULL,40,92,N'鑄鐵大小頭',NULL,N'FIT-REDUCER',N'PCS',1,NULL,N'660-DY-04|Row=114|ExcelRow=120|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=4吋×3吋|備註='),
(115,121,N'WH-DY-A-R05-L04',NULL,40,93,N'鑄鐵大小頭',NULL,N'FIT-REDUCER',N'PCS',6,NULL,N'660-DY-04|Row=115|ExcelRow=121|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=3吋×2.5吋|備註='),
(116,122,N'WH-DY-A-R05-L04',NULL,40,94,N'鑄鐵大小頭',NULL,N'FIT-REDUCER',N'PCS',2,NULL,N'660-DY-04|Row=116|ExcelRow=122|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=2.5吋×2吋|備註='),
(117,123,N'WH-DY-A-R05-L04',NULL,40,95,N'鑄鐵大小頭',NULL,N'FIT-REDUCER',N'PCS',2,NULL,N'660-DY-04|Row=117|ExcelRow=123|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=3吋×2吋|備註='),
(118,124,N'WH-DY-A-R05-L04',NULL,40,96,N'鑄鐵大小頭',NULL,N'FIT-REDUCER',N'PCS',2,NULL,N'660-DY-04|Row=118|ExcelRow=124|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=2.5吋×1吋|備註='),
(119,125,N'WH-DY-A-R05-L04',NULL,40,97,N'鑄鐵大小頭',NULL,N'FIT-REDUCER',N'PCS',8,NULL,N'660-DY-04|Row=119|ExcelRow=125|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=2.5吋×1.5吋|備註='),
(120,126,N'WH-DY-A-R05-L04',NULL,40,98,N'鑄鐵大小頭',NULL,N'FIT-REDUCER',N'PCS',2,NULL,N'660-DY-04|Row=120|ExcelRow=126|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=3吋×3/4吋|備註=原稿規格為3吋×6分'),
(121,127,N'WH-DY-A-R05-L04',NULL,40,99,N'鑄鐵大小頭',NULL,N'FIT-REDUCER',N'PCS',1,NULL,N'660-DY-04|Row=121|ExcelRow=127|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=3吋×1吋|備註='),
(122,128,N'WH-DY-A-R05-L04',NULL,41,100,N'鑄鐵三通',NULL,N'FIT-TEE',N'PCS',5,NULL,N'660-DY-04|Row=122|ExcelRow=128|原稿=A-R05 P15|工程用語=鑄鐵三通|原規格=2.5吋|備註='),
(123,129,N'WH-DY-A-R05-L04',NULL,41,101,N'鑄鐵三通',NULL,N'FIT-TEE',N'PCS',2,NULL,N'660-DY-04|Row=123|ExcelRow=129|原稿=A-R05 P15|工程用語=鑄鐵三通|原規格=3吋|備註='),
(124,130,N'WH-DY-A-R05-L04',NULL,41,102,N'鑄鐵三通',NULL,N'FIT-TEE',N'PCS',13,NULL,N'660-DY-04|Row=124|ExcelRow=130|原稿=A-R05 P15|工程用語=鑄鐵三通|原規格=3吋×1.5吋|備註=原稿以接口數量記錄；正式規格以主管徑×支管徑表示。'),
(125,131,N'WH-DY-A-R05-L04',NULL,41,103,N'鑄鐵三通',NULL,N'FIT-TEE',N'PCS',2,NULL,N'660-DY-04|Row=125|ExcelRow=131|原稿=A-R05 P15|工程用語=鑄鐵三通|原規格=2吋×1吋|備註=原稿以接口數量記錄；正式規格以主管徑×支管徑表示。'),
(126,132,N'WH-DY-A-R05-L04',NULL,41,104,N'鑄鐵三通',NULL,N'FIT-TEE',N'PCS',5,NULL,N'660-DY-04|Row=126|ExcelRow=132|原稿=A-R05 P15|工程用語=鑄鐵三通|原規格=4吋×3/4吋|備註=原稿以接口數量記錄；正式規格以主管徑×支管徑表示。'),
(127,133,N'WH-DY-A-R05-L04',NULL,41,105,N'鑄鐵三通',NULL,N'FIT-TEE',N'PCS',5,NULL,N'660-DY-04|Row=127|ExcelRow=133|原稿=A-R05 P15|工程用語=鑄鐵三通|原規格=4吋×1.5吋|備註=原稿以接口數量記錄；正式規格以主管徑×支管徑表示。'),
(128,134,N'WH-DY-A-R05-L04',NULL,41,106,N'鑄鐵三通',NULL,N'FIT-TEE',N'PCS',2,NULL,N'660-DY-04|Row=128|ExcelRow=134|原稿=A-R05 P15|工程用語=鑄鐵三通|原規格=3吋×2吋|備註=原稿記錄為2吋×3吋；依主管徑×支管徑規則正規化為3吋×2吋'),
(129,135,N'WH-DY-A-R05-L05',NULL,41,107,N'鑄鐵三通',NULL,N'FIT-TEE',N'PCS',2,NULL,N'660-DY-04|Row=129|ExcelRow=135|原稿=A-R05 P16|工程用語=鑄鐵三通|原規格=6吋|備註='),
(130,136,N'WH-DY-A-R05-L05',NULL,41,108,N'鑄鐵三通',NULL,N'FIT-TEE',N'PCS',2,NULL,N'660-DY-04|Row=130|ExcelRow=136|原稿=A-R05 P16|工程用語=鑄鐵三通|原規格=12吋×5吋|備註='),
(131,137,N'WH-DY-A-R05-L05',NULL,41,109,N'鑄鐵三通',NULL,N'FIT-TEE',N'PCS',1,NULL,N'660-DY-04|Row=131|ExcelRow=137|原稿=A-R05 P16|工程用語=鑄鐵三通|原規格=12吋×8吋|備註='),
(132,138,N'WH-DY-A-R05-L05',NULL,41,110,N'鑄鐵三通',NULL,N'FIT-TEE',N'PCS',1,NULL,N'660-DY-04|Row=132|ExcelRow=138|原稿=A-R05 P16|工程用語=鑄鐵三通|原規格=12吋|備註='),
(133,139,N'WH-DY-A-R05-L05',NULL,40,111,N'鑄鐵大小頭',NULL,N'FIT-REDUCER',N'PCS',1,NULL,N'660-DY-04|Row=133|ExcelRow=139|原稿=A-R05 P16|工程用語=鑄鐵大小頭|原規格=12吋×8吋|備註='),
(134,140,N'WH-DY-A-R06-L01',N'BIN-0063',33,112,N'PVC 90°彎頭',NULL,N'FIT-ELBOW',N'PCS',25,NULL,N'660-DY-04|Row=134|ExcelRow=140|原稿=A-R06 P01|工程用語=PVC 90°彎頭|原規格=2吋|備註='),
(135,141,N'WH-DY-A-R06-L01',N'BIN-0064',23,113,N'PVC 管接頭',NULL,N'FIT-CONNECTOR',N'PCS',2,NULL,N'660-DY-04|Row=135|ExcelRow=141|原稿=A-R06 P02|工程用語=PVC 管接|原規格=4吋|備註='),
(136,142,N'WH-DY-A-R06-L01',N'BIN-0064',24,NULL,N'PVC 45°彎頭',NULL,N'FIT-ELBOW',N'PCS',11,N'11個PVC 45°彎頭是否可辨識實際尺寸',N'660-DY-04|Row=136|ExcelRow=142|原稿=A-R06 P02|工程用語=PVC 45°彎頭|原規格=|備註=此批11個確實未記錄規格；請現場確認是否可辨識實際尺寸，若無法辨識則以無規格資料保留。|現場待確認=11個PVC 45°彎頭是否可辨識實際尺寸'),
(137,143,N'WH-DY-A-R06-L01',NULL,35,114,N'PVC 正T',NULL,N'FIT-TEE',N'PCS',35,NULL,N'660-DY-04|Row=137|ExcelRow=143|原稿=A-R06 P03|工程用語=PVC 正T|原規格=2吋|備註='),
(138,144,N'WH-DY-B-R03-L01',NULL,42,115,N'網路傳輸線',NULL,N'WEAK-DATA',N'CTN',4,NULL,N'660-DY-04|Row=138|ExcelRow=144|原稿=B-R01 P01|工程用語=網路線|原規格=Cat.6 / 1 Gbps|備註=PDF原記錄3箱；依現場照片確認為4箱'),
(139,145,N'WH-DY-B-R03-L01',NULL,43,NULL,N'不鏽鋼接電箱',NULL,N'ELEC-BOX',N'PCS',5,N'不鏽鋼接電箱第1種尺寸／型式',N'660-DY-04|Row=139|ExcelRow=145|原稿=B-R01 P01|工程用語=接電白鐵箱|原規格=|備註=此批不鏽鋼接電箱共有4種尺寸；目前實際尺寸尚未記錄，請工程師確認各筆尺寸／型式後再建立正式SKU。|現場待確認=不鏽鋼接電箱第1種尺寸／型式'),
(140,146,N'WH-DY-B-R03-L02',NULL,43,NULL,N'不鏽鋼接電箱',NULL,N'ELEC-BOX',N'PCS',2,N'不鏽鋼接電箱第2種尺寸／型式',N'660-DY-04|Row=140|ExcelRow=146|原稿=B-R01 P02|工程用語=接電白鐵箱 1|原規格=規格 1|備註=此批不鏽鋼接電箱共有4種尺寸；目前實際尺寸尚未記錄，請工程師確認各筆尺寸／型式後再建立正式SKU。|現場待確認=不鏽鋼接電箱第2種尺寸／型式'),
(141,147,N'WH-DY-B-R03-L02',NULL,43,NULL,N'不鏽鋼接電箱',NULL,N'ELEC-BOX',N'PCS',2,N'不鏽鋼接電箱第3種尺寸／型式',N'660-DY-04|Row=141|ExcelRow=147|原稿=B-R01 P02|工程用語=接電白鐵箱 2|原規格=規格 2|備註=此批不鏽鋼接電箱共有4種尺寸；目前實際尺寸尚未記錄，請工程師確認各筆尺寸／型式後再建立正式SKU。|現場待確認=不鏽鋼接電箱第3種尺寸／型式'),
(142,148,N'WH-DY-B-R03-L02',NULL,43,NULL,N'不鏽鋼接電箱',NULL,N'ELEC-BOX',N'PCS',1,N'不鏽鋼接電箱第4種尺寸／型式',N'660-DY-04|Row=142|ExcelRow=148|原稿=B-R01 P02|工程用語=接電白鐵箱 3|原規格=規格 3|備註=此批不鏽鋼接電箱共有4種尺寸；目前實際尺寸尚未記錄，請工程師確認各筆尺寸／型式後再建立正式SKU。|現場待確認=不鏽鋼接電箱第4種尺寸／型式'),
(143,149,N'WH-DY-B-R03-L03',NULL,44,116,N'FRCV 950°C 耐熱電纜',NULL,N'WIRE-CABLE',N'ROLL',5,NULL,N'660-DY-04|Row=143|ExcelRow=149|原稿=B-R01 P03|工程用語=FRCV 950°C / 1.6mm × 1C|原規格=1.6 mm × 1C / 200m|備註='),
(144,150,N'WH-DY-B-R03-L03',NULL,45,117,N'PVC 絕緣電線',NULL,N'WIRE-ELECTRIC',N'ROLL',3,NULL,N'660-DY-04|Row=144|ExcelRow=150|原稿=B-R01 P03|工程用語=PVC 絕緣電線|原規格=2.0 mm / 100m / 紅|備註='),
(145,151,N'WH-DY-B-R03-L03',NULL,44,118,N'FRCV 950°C 耐熱電纜',NULL,N'WIRE-CABLE',N'ROLL',6,NULL,N'660-DY-04|Row=145|ExcelRow=151|原稿=B-R01 P03|工程用語=FRCV 950°C / 1.6mm × 1C|原規格=1.6 mm × 1C / 200m / 白|備註='),
(146,152,N'WH-DY-B-R03-L03',NULL,45,119,N'PVC 絕緣電線',NULL,N'WIRE-ELECTRIC',N'ROLL',3,NULL,N'660-DY-04|Row=146|ExcelRow=152|原稿=B-R01 P03|工程用語=PVC 絕緣電線|原規格=2.0 mm / 100m / 白|備註='),
(147,153,N'WH-DY-B-R03-L03',NULL,46,120,N'600V 聚氯乙烯絕緣電線',NULL,N'WIRE-ELECTRIC',N'ROLL',1,NULL,N'660-DY-04|Row=147|ExcelRow=153|原稿=B-R01 P03|工程用語=600V 聚氯乙烯絕緣電線|原規格=3.5 mm² / 100m|備註='),
(148,154,N'WH-DY-B-R03-L03',NULL,47,121,N'HR-CV 380°C 耐熱電纜',NULL,N'WIRE-CABLE',N'ROLL',1,NULL,N'660-DY-04|Row=148|ExcelRow=154|原稿=B-R01 P03|工程用語=耐熱電纜 380°C|原規格=1.6 mm × 1C / 200m|備註='),
(149,155,N'WH-DY-B-R03-L03',NULL,48,122,N'FR-CV 950°C 耐熱電纜',NULL,N'WIRE-CABLE',N'ROLL',1,NULL,N'660-DY-04|Row=149|ExcelRow=155|原稿=B-R01 P03|工程用語=FR-CV 950°C|原規格=5.5 mm² × 1C / 100m|備註='),
(150,156,N'WH-DY-B-R03-L03',NULL,49,123,N'600V PVC 絕緣電線',NULL,N'WIRE-ELECTRIC',N'LOT',1,NULL,N'660-DY-04|Row=150|ExcelRow=156|原稿=B-R01 P03|工程用語=RoHS / 600V / 2.0mm|原規格=2.0 mm|備註=原稿記錄為散裝，未提供可確認數量|包裝=散裝'),
(151,157,N'WH-DY-B-R03-L04',NULL,50,124,N'HR-CV 380°C 耐熱遮蔽電纜',N'伸泰',N'WIRE-CABLE',N'ROLL',3,NULL,N'660-DY-04|Row=151|ExcelRow=157|原稿=B-R01 P04|工程用語=HR-CV 380°C 遮蔽電纜|原規格=1.25 mm² × 2C / 200m / 黑|備註='),
(152,158,N'WH-DY-B-R03-L04',NULL,51,125,N'HR-CV 380°C 耐熱遮蔽電纜',N'連米',N'WIRE-CABLE',N'ROLL',1,NULL,N'660-DY-04|Row=152|ExcelRow=158|原稿=B-R01 P04|工程用語=HR-CV 380°C 遮蔽電纜|原規格=1.25 mm² × 2C（1P）/ 200m / 黑|備註='),
(153,159,N'WH-DY-B-R03-L04',NULL,52,126,N'HR 耐熱電纜',NULL,N'WIRE-CABLE',N'M',50,NULL,N'660-DY-04|Row=153|ExcelRow=159|原稿=B-R01 P04|工程用語=HR 1.25 mm² × 2C|原規格=1.25 mm² × 2C / 黑|備註='),
(154,160,N'WH-DY-B-R03-L04',NULL,53,127,N'HR-CV 380°C 耐熱遮蔽電纜',NULL,N'WIRE-CABLE',N'M',30,NULL,N'660-DY-04|Row=154|ExcelRow=160|原稿=B-R01 P04|工程用語=HR-CV 380°C 遮蔽電纜|原規格=1.25 mm² × 2C（1P）/ 黑|備註='),
(155,161,N'WH-DY-B-R03-L04',NULL,48,128,N'FR-CV 950°C 耐熱電纜',NULL,N'WIRE-CABLE',N'ROLL',1,NULL,N'660-DY-04|Row=155|ExcelRow=161|原稿=B-R01 P04|工程用語=FR-CV 950°C|原規格=3.5 mm² × 1C / 200m / 黑|備註='),
(156,162,N'WH-DY-B-R03-L04',NULL,52,129,N'HR 耐熱電纜',NULL,N'WIRE-CABLE',N'LOT',1,NULL,N'660-DY-04|Row=156|ExcelRow=162|原稿=B-R01 P04|工程用語=HR / 2mm × 2C|原規格=2 mm × 2C / 黑|備註=原稿記錄為散裝，未提供可確認數量|包裝=散裝'),
(157,163,N'WH-DY-B-R03-L04',NULL,48,130,N'FR-CV 950°C 耐熱電纜',NULL,N'WIRE-CABLE',N'ROLL',4,NULL,N'660-DY-04|Row=157|ExcelRow=163|原稿=B-R01 P04|工程用語=FR-CV 950°C|原規格=5.5 mm² × 1C / 100m / 黑|備註='),
(158,164,N'WH-DY-B-R03-L05',NULL,54,131,N'PVC 絕緣接地線',NULL,N'FIT-CONNECTOR',N'M',152,NULL,N'660-DY-04|Row=158|ExcelRow=164|原稿=B-R01 P05|工程用語=接地線 PVC|原規格=60 mm² / 綠|備註='),
(159,165,N'WH-DY-B-R04-L03',NULL,45,132,N'PVC 絕緣電線',NULL,N'WIRE-ELECTRIC',N'ROLL',4,NULL,N'660-DY-04|Row=159|ExcelRow=165|原稿=B-R02 P01|工程用語=PVC 綠|原規格=2.0 mm / 100m / 綠|備註='),
(160,166,N'WH-DY-B-R04-L03',NULL,45,133,N'PVC 絕緣電線',NULL,N'WIRE-ELECTRIC',N'ROLL',1,NULL,N'660-DY-04|Row=160|ExcelRow=166|原稿=B-R02 P01|工程用語=PVC|原規格=5.5 mm / 100m / 綠|備註='),
(161,167,N'WH-DY-B-R04-L03',NULL,48,134,N'FR-CV 950°C 耐熱電纜',NULL,N'WIRE-CABLE',N'LOT',1,NULL,N'660-DY-04|Row=161|ExcelRow=167|原稿=B-R02 P01|工程用語=FR-CV 950°C|原規格=1.6 mm² × 1C / 200m / 紅|備註=原稿記錄為散裝，未提供可確認數量|包裝=散裝'),
(162,168,N'WH-DY-B-R04-L03',NULL,55,135,N'UL AWM 電子設備配線',NULL,N'WIRE-ELECTRIC',N'ROLL',3,NULL,N'660-DY-04|Row=162|ExcelRow=168|原稿=B-R02 P01|工程用語=AWM / UL 線|原規格=A+TCB+總地 / 300m|備註='),
(163,169,N'WH-DY-B-R04-L03',NULL,56,136,N'雙隔離電腦線',NULL,N'WEAK-DATA',N'ROLL',1,NULL,N'660-DY-04|Row=163|ExcelRow=169|原稿=B-R02 P01|工程用語=雙隔電腦線|原規格=200m / 藍|備註='),
(164,170,N'WH-DY-B-R05-L01',NULL,57,137,N'金屬軟管',NULL,N'PIPE-FLEX',N'ROLL',2,NULL,N'660-DY-04|Row=164|ExcelRow=170|原稿=B-R03 P01|工程用語=金屬軟管|原規格=2吋 / 50m|備註='),
(165,171,N'WH-DY-B-R05-L01',NULL,57,138,N'金屬軟管',NULL,N'PIPE-FLEX',N'ROLL',1,NULL,N'660-DY-04|Row=165|ExcelRow=171|原稿=B-R03 P01|工程用語=金屬軟管|原規格=1吋 / 50m|備註='),
(166,172,N'WH-DY-B-R05-L01',NULL,57,139,N'金屬軟管',NULL,N'PIPE-FLEX',N'ROLL',1,N'確認金屬軟管實際管徑',N'660-DY-04|Row=166|ExcelRow=172|原稿=B-R03 P01|工程用語=金屬軟管|原規格=1-1/4吋 / 50m|備註=原稿規格為1.2吋 / 50m，已正規化為1-1/4吋 / 50m；仍請工程師確認實際管徑。|現場待確認=確認金屬軟管實際管徑'),
(167,173,N'WH-DY-B-R05-L01',NULL,57,140,N'金屬軟管',NULL,N'PIPE-FLEX',N'ROLL',2,NULL,N'660-DY-04|Row=167|ExcelRow=173|原稿=B-R03 P01|工程用語=金屬軟管|原規格=2.5吋 / 10m|備註=原稿50M已劃除，最終記錄為10M。'),
(168,174,N'WH-DY-B-R05-L02',N'BIN-0080',58,141,N'不鏽鋼八角接線盒',NULL,N'ELEC-BOX',N'PCS',52,NULL,N'660-DY-04|Row=168|ExcelRow=174|原稿=B-R03 P02|工程用語=白鐵八角盒／6cm／3孔6分|原規格=6 cm / 3孔3/4吋|備註=原稿規格為6cm / 3孔6分；6分依既定規則正規化為3/4吋。'),
(169,175,N'WH-DY-B-R05-L03',N'BIN-0081',58,142,N'不鏽鋼八角接線盒',NULL,N'ELEC-BOX',N'PCS',20,NULL,N'660-DY-04|Row=169|ExcelRow=175|原稿=B-R03 P03|工程用語=白鐵八角盒／5cm／6孔3分|原規格=5 cm / 6孔3/4吋|備註=原稿規格為5cm / 6孔3分；已確認為6個出線孔、孔徑3/4吋（約22mm規格）。'),
(170,176,N'WH-DY-B-R05-L03',N'BIN-0081',59,143,N'不鏽鋼單連接線盒',NULL,N'ELEC-BOX',N'PCS',20,NULL,N'660-DY-04|Row=170|ExcelRow=176|原稿=B-R03 P03|工程用語=白鐵單連盒／1吋|原規格=1吋|備註='),
(171,177,N'WH-DY-B-R05-L02',N'BIN-0082',59,144,N'不鏽鋼單連接線盒',NULL,N'ELEC-BOX',N'PCS',47,NULL,N'660-DY-04|Row=171|ExcelRow=177|原稿=B-R03 P04|工程用語=白鐵單連盒／6分|原規格=3/4吋|備註=原稿規格為6分，依既定規則正規化為3/4吋；原稿數量有塗改，最終記錄為47。'),
(172,178,N'WH-DY-B-R05-L02',N'BIN-0083',60,145,N'熱浸鍍鋅單聯接線盒',NULL,N'ELEC-BOX',N'PCS',21,NULL,N'660-DY-04|Row=172|ExcelRow=178|原稿=B-R03 P05|工程用語=熱浸單連盒／6分3L|原規格=1-Gang / 3孔 / 3/4吋|備註=工程用語：熱浸單連盒／6分3L。正式屬性：型式=1-Gang（單聯）、孔數=3、孔徑=3/4吋、表面處理=熱浸鍍鋅；材質本體留空。'),
(173,179,N'WH-DY-B-R05-L03',N'BIN-0084',58,146,N'不鏽鋼八角接線盒',NULL,N'ELEC-BOX',N'PCS',57,NULL,N'660-DY-04|Row=173|ExcelRow=179|原稿=B-R03 P06|工程用語=白鐵八角盒／6分／8cm|原規格=3/4吋 / 8 cm|備註=原稿規格為6分 / 8cm；6分依既定規則正規化為3/4吋。'),
(174,180,N'WH-DY-B-R05-L03',N'BIN-0085',61,147,N'不鏽鋼八角接線盒（雙開口型）',NULL,N'ELEC-BOX',N'PCS',50,NULL,N'660-DY-04|Row=174|ExcelRow=180|原稿=B-R03 P07|工程用語=白鐵八角盒／雙開口／8cm|原規格=8 cm|備註='),
(175,181,N'WH-DY-B-R05-L03',N'BIN-0086',58,148,N'不鏽鋼八角接線盒',NULL,N'ELEC-BOX',N'PCS',80,NULL,N'660-DY-04|Row=175|ExcelRow=181|原稿=B-R03 P08|工程用語=白鐵八角盒／4分孔／6cm|原規格=1/2吋孔 / 6 cm|備註=原稿規格為4分孔 / 6cm；4分依既定規則正規化為1/2吋。'),
(176,182,N'WH-DY-B-R05-L03',N'BIN-0087',58,146,N'不鏽鋼八角接線盒',NULL,N'ELEC-BOX',N'PCS',45,NULL,N'660-DY-04|Row=176|ExcelRow=182|原稿=B-R03 P09|工程用語=白鐵八角盒／6分孔／8cm深|原規格=3/4吋孔 / 8 cm|備註=原稿為6分孔／8cm深；6分依既定規則正規化為3/4吋孔。「深」為原稿描述，正式規格保留尺寸8 cm。'),
(177,183,N'WH-DY-C-R01-L01',N'BIN-0104',62,149,N'不鏽鋼管束',NULL,N'SUP-CLAMP',N'PCS',24,NULL,N'660-DY-04|Row=177|ExcelRow=183|原稿=C-R01 P01|工程用語=白鐵管束|原規格=6吋|備註='),
(178,184,N'WH-DY-C-R01-L01',NULL,63,150,N'CIP 管用不鏽鋼管束',NULL,N'SUP-CLAMP',N'PCS',14,NULL,N'660-DY-04|Row=178|ExcelRow=184|原稿=C-R01 P02|工程用語=白鐵管束（CIP管）|原規格=6吋|備註=原稿 BinCode 未確認，暫留空。'),
(179,185,N'WH-DY-C-R01-L01',N'BIN-0105',63,150,N'CIP 管用不鏽鋼管束',NULL,N'SUP-CLAMP',N'PCS',18,NULL,N'660-DY-04|Row=179|ExcelRow=185|原稿=C-R01 P03|工程用語=白鐵管束（CIP管）|原規格=6吋|備註='),
(180,186,N'WH-DY-C-R01-L01',N'BIN-0106',64,151,N'鑄鐵 90° 彎頭',NULL,N'FIT-ELBOW',N'PCS',21,NULL,N'660-DY-04|Row=180|ExcelRow=186|原稿=C-R01 P04|工程用語=鑄鐵90度彎頭|原規格=2吋|備註='),
(181,187,N'WH-DY-C-R01-L02',N'BIN-0107',64,152,N'鑄鐵 90° 彎頭',NULL,N'FIT-ELBOW',N'PCS',84,NULL,N'660-DY-04|Row=181|ExcelRow=187|原稿=C-R01 P05|工程用語=鑄鐵90度彎頭|原規格=1吋|備註='),
(182,188,N'WH-DY-C-R01-L02',N'BIN-0108',41,103,N'鑄鐵三通',NULL,N'FIT-TEE',N'PCS',82,NULL,N'660-DY-04|Row=182|ExcelRow=188|原稿=C-R01 P06|工程用語=鑄鐵三通／2''×1''|原規格=2吋 × 1吋|備註='),
(183,189,N'WH-DY-C-R01-L04',N'BIN-0113',65,153,N'機械式接頭',NULL,N'FIT-CONNECTOR',N'PCS',41,NULL,N'660-DY-04|Row=183|ExcelRow=189|原稿=C-R01 P07|工程用語=機械接頭|原規格=3吋|備註='),
(184,190,N'WH-DY-C-R01-L04',N'BIN-0114',65,154,N'機械式接頭',NULL,N'FIT-CONNECTOR',N'PCS',8,NULL,N'660-DY-04|Row=184|ExcelRow=190|原稿=C-R01 P09|工程用語=機械接頭|原規格=4吋|備註='),
(185,191,N'WH-DY-C-R01-L04',N'BIN-0114',65,155,N'機械式接頭',NULL,N'FIT-CONNECTOR',N'PCS',18,NULL,N'660-DY-04|Row=185|ExcelRow=191|原稿=C-R01 P09|工程用語=機械接頭|原規格=6吋|備註='),
(186,192,N'WH-DY-C-R01-L05',N'BIN-0116',66,156,N'不鏽鋼 U 型環',NULL,N'SUP-CLAMP',N'PCS',134,N'確認不鏽鋼U型環實際尺寸',N'660-DY-04|Row=186|ExcelRow=192|原稿=C-R01 P10|工程用語=白鐵 U 環|原規格=1-1/4吋|備註=原稿規格為1.2吋，已正規化為1-1/4吋；仍請工程師確認實際尺寸。|現場待確認=確認不鏽鋼U型環實際尺寸'),
(187,193,N'WH-DY-C-R02-L01',N'BIN-0129',62,157,N'不鏽鋼管束',NULL,N'SUP-CLAMP',N'PCS',52,NULL,N'660-DY-04|Row=187|ExcelRow=193|原稿=C-R02 P01|工程用語=白鐵管束|原規格=4吋|備註='),
(188,194,N'WH-DY-C-R02-L01',N'BIN-0120',62,157,N'不鏽鋼管束',NULL,N'SUP-CLAMP',N'PCS',57,NULL,N'660-DY-04|Row=188|ExcelRow=194|原稿=C-R02 P02|工程用語=白鐵束環|原規格=4吋|備註='),
(189,195,N'WH-DY-C-R02-L01',N'BIN-0121',62,157,N'不鏽鋼管束',NULL,N'SUP-CLAMP',N'PCS',14,NULL,N'660-DY-04|Row=189|ExcelRow=195|原稿=C-R02 P03|工程用語=白鐵束環|原規格=4吋|備註='),
(190,196,N'WH-DY-C-R02-L01',N'BIN-0121',62,158,N'不鏽鋼管束',NULL,N'SUP-CLAMP',N'PCS',27,NULL,N'660-DY-04|Row=190|ExcelRow=196|原稿=C-R02 P03|工程用語=白鐵束環|原規格=2吋|備註='),
(191,197,N'WH-DY-C-R02-L02',N'BIN-0122',67,159,N'鑄鐵正三通',NULL,N'FIT-TEE',N'PCS',57,NULL,N'660-DY-04|Row=191|ExcelRow=197|原稿=C-R02 P04|工程用語=正三通／鑄鐵|原規格=1吋|備註='),
(192,198,N'WH-DY-C-R02-L04',N'BIN-0131',65,155,N'機械式接頭',NULL,N'FIT-CONNECTOR',N'PCS',20,NULL,N'660-DY-04|Row=192|ExcelRow=198|原稿=C-R02 P05|工程用語=機械接頭|原規格=6吋|備註='),
(193,199,N'WH-DY-C-R02-L04',N'BIN-0132',65,155,N'機械式接頭',NULL,N'FIT-CONNECTOR',N'PCS',20,NULL,N'660-DY-04|Row=193|ExcelRow=199|原稿=C-R02 P06|工程用語=機械接頭|原規格=6吋|備註='),
(194,200,N'WH-DY-C-R02-L04',N'BIN-0133',65,155,N'機械式接頭',NULL,N'FIT-CONNECTOR',N'PCS',20,NULL,N'660-DY-04|Row=194|ExcelRow=200|原稿=C-R02 P07|工程用語=機械接頭|原規格=6吋|備註='),
(195,201,N'WH-DY-C-R02-L04',N'BIN-0134',65,155,N'機械式接頭',NULL,N'FIT-CONNECTOR',N'PCS',15,NULL,N'660-DY-04|Row=195|ExcelRow=201|原稿=C-R02 P08|工程用語=機械接頭|原規格=6吋|備註='),
(196,202,N'WH-DY-C-R02-L04',N'BIN-0134',65,153,N'機械式接頭',NULL,N'FIT-CONNECTOR',N'PCS',14,NULL,N'660-DY-04|Row=196|ExcelRow=202|原稿=C-R02 P08|工程用語=機械接頭|原規格=3吋|備註='),
(197,203,N'WH-DY-C-R02-L04',N'BIN-0136',68,160,N'雙層吊架',NULL,N'SUP-HANGER',N'PCS',32,NULL,N'660-DY-04|Row=197|ExcelRow=203|原稿=C-R02 P09|工程用語=雙層吊架|原規格=2.5吋|備註='),
(198,204,N'WH-DY-C-R02-L04',N'BIN-0136',68,161,N'雙層吊架',NULL,N'SUP-HANGER',N'PCS',57,N'確認雙層吊架實際尺寸',N'660-DY-04|Row=198|ExcelRow=204|原稿=C-R02 P09|工程用語=雙層吊架|原規格=1-1/4吋|備註=原稿規格為1.2吋，已正規化為1-1/4吋；正式資料先採1-1/4吋，仍請工程師確認實際尺寸。|現場待確認=確認雙層吊架實際尺寸'),
(199,205,N'WH-DY-C-R02-L05',N'BIN-0137',69,162,N'熱浸鍍鋅雙層吊架',NULL,N'SUP-HANGER',N'PCS',7,NULL,N'660-DY-04|Row=199|ExcelRow=205|原稿=C-R02 P10|工程用語=雙層吊架（熱浸）|原規格=5吋|備註=規格=5吋；表面處理=熱浸鍍鋅；材質本體留空。'),
(200,206,N'WH-DY-C-R02-L05',N'BIN-0137',69,163,N'熱浸鍍鋅雙層吊架',NULL,N'SUP-HANGER',N'PCS',9,NULL,N'660-DY-04|Row=200|ExcelRow=206|原稿=C-R02 P10|工程用語=雙層吊架（熱浸）|原規格=4吋|備註=規格=4吋；表面處理=熱浸鍍鋅；材質本體留空。'),
(201,207,N'WH-DY-C-R02-L05',N'BIN-0138',70,164,N'雙層吊掛',NULL,N'SUP-HANGER',N'PCS',33,NULL,N'660-DY-04|Row=201|ExcelRow=207|原稿=C-R02 P11|工程用語=雙層吊掛|原規格=6吋|備註=');
CREATE TABLE #Category(Code nvarchar(50) COLLATE DATABASE_DEFAULT PRIMARY KEY,Name nvarchar(150) COLLATE DATABASE_DEFAULT NOT NULL,ParentCode nvarchar(50) COLLATE DATABASE_DEFAULT NULL,SortOrder int NOT NULL);
INSERT #Category VALUES
(N'FITTING',N'管件',NULL,10),
(N'FIT-ELBOW',N'彎頭',N'FITTING',20),
(N'FIT-TEE',N'三通／四通',N'FITTING',30),
(N'FIT-REDUCER',N'大小頭',N'FITTING',40),
(N'FIT-CONNECTOR',N'接頭／塞頭／清潔口',N'FITTING',50),
(N'PIPE',N'管材',NULL,60),
(N'PIPE-FLEX',N'金屬軟管',N'PIPE',70),
(N'ELECTRIC',N'電氣材料',NULL,80),
(N'ELEC-BOX',N'接線盒／接電箱',N'ELECTRIC',90),
(N'ELEC-BUSH',N'護口／護線套',N'ELECTRIC',100),
(N'SUPPORT',N'支撐固定材料',NULL,110),
(N'SUP-CLAMP',N'管束／固定環',N'SUPPORT',120),
(N'SUP-HANGER',N'吊架／吊掛',N'SUPPORT',130),
(N'WIRE',N'線材',NULL,140),
(N'WIRE-CABLE',N'電纜',N'WIRE',150),
(N'WIRE-ELECTRIC',N'電線／配線',N'WIRE',160),
(N'WEAK',N'弱電材料',NULL,170),
(N'WEAK-DATA',N'網路／電腦線',N'WEAK',180);
CREATE TABLE #Unit(Code nvarchar(20) COLLATE DATABASE_DEFAULT PRIMARY KEY,Name nvarchar(50) COLLATE DATABASE_DEFAULT NOT NULL,Symbol nvarchar(50) COLLATE DATABASE_DEFAULT NOT NULL,Category nvarchar(30) COLLATE DATABASE_DEFAULT NOT NULL);
INSERT #Unit VALUES
(N'CTN',N'箱',N'箱',N'COUNT'),
(N'INCH',N'吋',N'in',N'LENGTH'),
(N'CM',N'公分',N'cm',N'LENGTH'),
(N'MM',N'毫米',N'mm',N'LENGTH'),
(N'MM2',N'平方毫米',N'mm²',N'AREA'),
(N'DEG',N'度',N'°',N'ANGLE'),
(N'V',N'伏特',N'V',N'VOLTAGE'),
(N'DEGC',N'攝氏度',N'°C',N'TEMPERATURE');
CREATE TABLE #Attribute(Code nvarchar(50) COLLATE DATABASE_DEFAULT PRIMARY KEY,Name nvarchar(100) COLLATE DATABASE_DEFAULT NOT NULL,DataType nvarchar(20) COLLATE DATABASE_DEFAULT NOT NULL,UnitCode nvarchar(20) COLLATE DATABASE_DEFAULT NULL,SortOrder int NOT NULL);
INSERT #Attribute VALUES
(N'PORT1_IN',N'接口尺寸1',N'Number',N'INCH',10),
(N'PORT2_IN',N'接口尺寸2',N'Number',N'INCH',20),
(N'PORT3_IN',N'接口尺寸3',N'Number',N'INCH',30),
(N'HOLE_IN',N'孔徑',N'Number',N'INCH',40),
(N'SIZE_CM',N'尺寸',N'Number',N'CM',50),
(N'LENGTH_M',N'長度',N'Number',N'M',60),
(N'WIRE_MM',N'線徑',N'Number',N'MM',70),
(N'AREA_MM2',N'截面積',N'Number',N'MM2',80),
(N'CORES',N'芯數',N'Number',NULL,90),
(N'PAIRS',N'對數',N'Number',NULL,100),
(N'HOLES',N'孔數',N'Number',NULL,110),
(N'ANGLE',N'角度',N'Number',N'DEG',120),
(N'VOLTAGE',N'額定電壓',N'Number',N'V',130),
(N'TEMPERATURE',N'耐熱溫度',N'Number',N'DEGC',140),
(N'MATERIAL',N'材質',N'Text',NULL,150),
(N'FINISH',N'表面處理',N'Text',NULL,160),
(N'COLOR',N'顏色',N'Text',NULL,170),
(N'FORM',N'型式',N'Text',NULL,180),
(N'NETWORK',N'傳輸規格',N'Text',NULL,190);
CREATE TABLE #Value(SkuKey int NOT NULL,AttributeCode nvarchar(50) COLLATE DATABASE_DEFAULT NOT NULL,ValueText nvarchar(1000) COLLATE DATABASE_DEFAULT NULL,ValueNumber decimal(18,6) NULL,PRIMARY KEY(SkuKey,AttributeCode));
INSERT #Value VALUES
(1,N'PORT1_IN',NULL,0.75),
(2,N'PORT1_IN',NULL,0.5),
(3,N'PORT1_IN',NULL,1),
(4,N'PORT1_IN',NULL,1.5),
(5,N'ANGLE',NULL,90),
(5,N'PORT1_IN',NULL,1),
(6,N'ANGLE',NULL,90),
(6,N'PORT1_IN',NULL,0.75),
(7,N'ANGLE',NULL,45),
(7,N'PORT1_IN',NULL,1),
(8,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(8,N'ANGLE',NULL,90),
(8,N'PORT1_IN',NULL,0.75),
(9,N'ANGLE',NULL,45),
(9,N'PORT1_IN',NULL,1.5),
(10,N'ANGLE',NULL,90),
(10,N'PORT1_IN',NULL,1.5),
(11,N'ANGLE',NULL,45),
(11,N'PORT1_IN',NULL,0.75),
(12,N'PORT1_IN',NULL,4),
(13,N'PORT1_IN',NULL,1.25),
(14,N'PORT1_IN',NULL,1.25),
(15,N'PORT1_IN',NULL,2.5),
(16,N'PORT1_IN',NULL,0.75),
(17,N'PORT1_IN',NULL,5),
(18,N'PORT1_IN',NULL,4),
(19,N'PORT1_IN',NULL,3),
(20,N'PORT1_IN',NULL,1.5),
(21,N'HOLE_IN',NULL,2),
(22,N'MATERIAL',N'鍍鋅',NULL),
(22,N'PORT1_IN',NULL,4),
(23,N'MATERIAL',N'鍍鋅',NULL),
(23,N'PORT1_IN',NULL,5),
(24,N'PORT1_IN',NULL,1),
(25,N'PORT1_IN',NULL,2),
(26,N'PORT1_IN',NULL,1),
(27,N'ANGLE',NULL,90),
(27,N'PORT1_IN',NULL,1.25),
(28,N'ANGLE',NULL,90),
(28,N'PORT1_IN',NULL,1),
(29,N'ANGLE',NULL,45),
(29,N'PORT1_IN',NULL,1),
(30,N'MATERIAL',N'熱浸鍍鋅',NULL),
(30,N'SIZE_CM',NULL,4.5),
(31,N'MATERIAL',N'熱浸鍍鋅',NULL),
(31,N'SIZE_CM',NULL,2.5),
(32,N'MATERIAL',N'熱浸鍍鋅',NULL),
(33,N'MATERIAL',N'鑄鐵',NULL),
(33,N'HOLE_IN',NULL,1),
(34,N'MATERIAL',N'鑄鐵',NULL),
(34,N'HOLE_IN',NULL,1),
(35,N'HOLE_IN',NULL,1),
(36,N'HOLE_IN',NULL,0.75),
(37,N'HOLE_IN',NULL,1),
(38,N'MATERIAL',N'鍍鋅鋼',NULL),
(38,N'PORT1_IN',NULL,1),
(39,N'HOLE_IN',NULL,5),
(40,N'HOLE_IN',NULL,3),
(41,N'MATERIAL',N'PVC',NULL),
(41,N'COLOR',N'橘色',NULL),
(41,N'ANGLE',NULL,45),
(41,N'PORT1_IN',NULL,10),
(42,N'MATERIAL',N'PVC',NULL),
(42,N'COLOR',N'橘色',NULL),
(42,N'ANGLE',NULL,45),
(42,N'PORT1_IN',NULL,12),
(43,N'MATERIAL',N'PVC',NULL),
(43,N'PORT1_IN',NULL,2),
(44,N'MATERIAL',N'PVC',NULL),
(44,N'PORT1_IN',NULL,1.25),
(45,N'MATERIAL',N'PVC',NULL),
(45,N'ANGLE',NULL,45),
(45,N'PORT1_IN',NULL,1.5),
(46,N'MATERIAL',N'PVC',NULL),
(46,N'PORT1_IN',NULL,0.75),
(47,N'MATERIAL',N'PVC',NULL),
(47,N'COLOR',N'橘色',NULL),
(47,N'PORT1_IN',NULL,8),
(48,N'MATERIAL',N'PVC',NULL),
(48,N'COLOR',N'橘色',NULL),
(48,N'ANGLE',NULL,90),
(48,N'PORT1_IN',NULL,6),
(49,N'MATERIAL',N'PVC',NULL),
(49,N'COLOR',N'橘色',NULL),
(49,N'ANGLE',NULL,90),
(49,N'PORT1_IN',NULL,8),
(50,N'MATERIAL',N'PVC',NULL),
(50,N'COLOR',N'橘色',NULL),
(50,N'PORT1_IN',NULL,6),
(51,N'MATERIAL',N'PVC',NULL),
(51,N'COLOR',N'橘色',NULL),
(51,N'PORT1_IN',NULL,8),
(52,N'MATERIAL',N'PVC',NULL),
(52,N'COLOR',N'橘色',NULL),
(52,N'PORT1_IN',NULL,10),
(53,N'MATERIAL',N'PVC',NULL),
(53,N'COLOR',N'橘色',NULL),
(53,N'PORT1_IN',NULL,12),
(54,N'MATERIAL',N'PVC',NULL),
(54,N'COLOR',N'橘色',NULL),
(54,N'ANGLE',NULL,45),
(54,N'PORT1_IN',NULL,5),
(55,N'MATERIAL',N'PVC',NULL),
(55,N'COLOR',N'橘色',NULL),
(55,N'ANGLE',NULL,45),
(55,N'PORT1_IN',NULL,8),
(56,N'MATERIAL',N'PVC',NULL),
(56,N'COLOR',N'橘色',NULL),
(56,N'ANGLE',NULL,45),
(56,N'PORT1_IN',NULL,2),
(57,N'MATERIAL',N'PVC',NULL),
(57,N'COLOR',N'橘色',NULL),
(57,N'ANGLE',NULL,45),
(57,N'PORT1_IN',NULL,3),
(58,N'MATERIAL',N'PVC',NULL),
(58,N'COLOR',N'橘色',NULL),
(58,N'PORT1_IN',NULL,6),
(58,N'PORT2_IN',NULL,4),
(59,N'MATERIAL',N'PVC',NULL),
(59,N'COLOR',N'橘色',NULL),
(59,N'PORT1_IN',NULL,6),
(59,N'PORT2_IN',NULL,2),
(60,N'MATERIAL',N'PVC',NULL),
(60,N'COLOR',N'橘色',NULL),
(60,N'PORT1_IN',NULL,6),
(60,N'PORT2_IN',NULL,4),
(61,N'MATERIAL',N'PVC',NULL),
(61,N'COLOR',N'橘色',NULL),
(61,N'PORT1_IN',NULL,6),
(61,N'PORT2_IN',NULL,6),
(62,N'MATERIAL',N'PVC',NULL),
(62,N'COLOR',N'橘色',NULL),
(62,N'PORT1_IN',NULL,8),
(62,N'PORT2_IN',NULL,4),
(63,N'MATERIAL',N'PVC',NULL),
(63,N'COLOR',N'橘色',NULL),
(63,N'ANGLE',NULL,45),
(63,N'PORT1_IN',NULL,2),
(64,N'MATERIAL',N'PVC',NULL),
(64,N'COLOR',N'橘色',NULL),
(64,N'PORT1_IN',NULL,8),
(64,N'PORT2_IN',NULL,5),
(65,N'MATERIAL',N'PVC',NULL),
(65,N'COLOR',N'橘色',NULL),
(65,N'PORT1_IN',NULL,8),
(65,N'PORT2_IN',NULL,8),
(66,N'MATERIAL',N'PVC',NULL),
(66,N'COLOR',N'橘色',NULL),
(66,N'PORT1_IN',NULL,12),
(66,N'PORT2_IN',NULL,5),
(67,N'MATERIAL',N'PVC',NULL),
(67,N'ANGLE',NULL,90),
(67,N'PORT1_IN',NULL,1),
(68,N'MATERIAL',N'PVC',NULL),
(68,N'ANGLE',NULL,90),
(68,N'PORT1_IN',NULL,1.5),
(69,N'MATERIAL',N'PVC',NULL),
(69,N'PORT1_IN',NULL,2),
(69,N'PORT2_IN',NULL,1.5),
(70,N'MATERIAL',N'PVC',NULL),
(70,N'PORT1_IN',NULL,2),
(70,N'PORT2_IN',NULL,1),
(71,N'MATERIAL',N'PVC',NULL),
(71,N'PORT1_IN',NULL,0.75),
(72,N'MATERIAL',N'PVC',NULL),
(72,N'PORT1_IN',NULL,1),
(72,N'PORT2_IN',NULL,0.75),
(72,N'PORT3_IN',NULL,1),
(73,N'MATERIAL',N'PVC',NULL),
(73,N'PORT1_IN',NULL,2),
(73,N'PORT2_IN',NULL,1),
(73,N'PORT3_IN',NULL,1),
(74,N'MATERIAL',N'鑄鐵',NULL),
(74,N'ANGLE',NULL,45),
(74,N'PORT1_IN',NULL,3),
(75,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(75,N'ANGLE',NULL,45),
(75,N'PORT1_IN',NULL,2.5),
(76,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(76,N'ANGLE',NULL,45),
(76,N'PORT1_IN',NULL,3),
(77,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(77,N'ANGLE',NULL,45),
(77,N'PORT1_IN',NULL,1.5),
(78,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(78,N'ANGLE',NULL,45),
(78,N'PORT1_IN',NULL,5),
(79,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(79,N'PORT1_IN',NULL,4),
(79,N'PORT2_IN',NULL,3),
(80,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(80,N'PORT1_IN',NULL,2.5),
(81,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(81,N'PORT1_IN',NULL,3),
(82,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(82,N'PORT1_IN',NULL,2.5),
(82,N'PORT2_IN',NULL,0.75),
(83,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(83,N'PORT1_IN',NULL,3),
(83,N'PORT2_IN',NULL,0.75),
(84,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(84,N'PORT1_IN',NULL,3),
(84,N'PORT2_IN',NULL,2),
(85,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(85,N'PORT1_IN',NULL,2.5),
(85,N'PORT2_IN',NULL,1.5),
(86,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(86,N'PORT1_IN',NULL,2),
(86,N'PORT2_IN',NULL,1),
(87,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(87,N'PORT1_IN',NULL,1),
(87,N'PORT2_IN',NULL,0.5),
(88,N'MATERIAL',N'鑄鐵',NULL),
(88,N'ANGLE',NULL,45),
(88,N'PORT1_IN',NULL,2.5),
(89,N'MATERIAL',N'鑄鐵',NULL),
(89,N'ANGLE',NULL,45),
(89,N'PORT1_IN',NULL,2),
(90,N'MATERIAL',N'鑄鐵',NULL),
(90,N'PORT1_IN',NULL,4),
(90,N'PORT2_IN',NULL,2),
(91,N'MATERIAL',N'鑄鐵',NULL),
(91,N'PORT1_IN',NULL,4),
(91,N'PORT2_IN',NULL,2.5),
(92,N'MATERIAL',N'鑄鐵',NULL),
(92,N'PORT1_IN',NULL,4),
(92,N'PORT2_IN',NULL,3),
(93,N'MATERIAL',N'鑄鐵',NULL),
(93,N'PORT1_IN',NULL,3),
(93,N'PORT2_IN',NULL,2.5),
(94,N'MATERIAL',N'鑄鐵',NULL),
(94,N'PORT1_IN',NULL,2.5),
(94,N'PORT2_IN',NULL,2),
(95,N'MATERIAL',N'鑄鐵',NULL),
(95,N'PORT1_IN',NULL,3),
(95,N'PORT2_IN',NULL,2),
(96,N'MATERIAL',N'鑄鐵',NULL),
(96,N'PORT1_IN',NULL,2.5),
(96,N'PORT2_IN',NULL,1),
(97,N'MATERIAL',N'鑄鐵',NULL),
(97,N'PORT1_IN',NULL,2.5),
(97,N'PORT2_IN',NULL,1.5),
(98,N'MATERIAL',N'鑄鐵',NULL),
(98,N'PORT1_IN',NULL,3),
(98,N'PORT2_IN',NULL,0.75),
(99,N'MATERIAL',N'鑄鐵',NULL),
(99,N'PORT1_IN',NULL,3),
(99,N'PORT2_IN',NULL,1),
(100,N'MATERIAL',N'鑄鐵',NULL),
(100,N'PORT1_IN',NULL,2.5),
(101,N'MATERIAL',N'鑄鐵',NULL),
(101,N'PORT1_IN',NULL,3),
(102,N'MATERIAL',N'鑄鐵',NULL),
(102,N'PORT1_IN',NULL,3),
(102,N'PORT2_IN',NULL,1.5),
(103,N'MATERIAL',N'鑄鐵',NULL),
(103,N'PORT1_IN',NULL,2),
(103,N'PORT2_IN',NULL,1),
(104,N'MATERIAL',N'鑄鐵',NULL),
(104,N'PORT1_IN',NULL,4),
(104,N'PORT2_IN',NULL,0.75),
(105,N'MATERIAL',N'鑄鐵',NULL),
(105,N'PORT1_IN',NULL,4),
(105,N'PORT2_IN',NULL,1.5),
(106,N'MATERIAL',N'鑄鐵',NULL),
(106,N'PORT1_IN',NULL,3),
(106,N'PORT2_IN',NULL,2),
(107,N'MATERIAL',N'鑄鐵',NULL),
(107,N'PORT1_IN',NULL,6),
(108,N'MATERIAL',N'鑄鐵',NULL),
(108,N'PORT1_IN',NULL,12),
(108,N'PORT2_IN',NULL,5),
(109,N'MATERIAL',N'鑄鐵',NULL),
(109,N'PORT1_IN',NULL,12),
(109,N'PORT2_IN',NULL,8),
(110,N'MATERIAL',N'鑄鐵',NULL),
(110,N'PORT1_IN',NULL,12),
(111,N'MATERIAL',N'鑄鐵',NULL),
(111,N'PORT1_IN',NULL,12),
(111,N'PORT2_IN',NULL,8),
(112,N'MATERIAL',N'PVC',NULL),
(112,N'ANGLE',NULL,90),
(112,N'PORT1_IN',NULL,2),
(113,N'MATERIAL',N'PVC',NULL),
(113,N'PORT1_IN',NULL,4),
(114,N'MATERIAL',N'PVC',NULL),
(114,N'PORT1_IN',NULL,2),
(115,N'NETWORK',N'Cat.6 / 1 Gbps',NULL),
(116,N'TEMPERATURE',NULL,950),
(116,N'LENGTH_M',NULL,200),
(116,N'WIRE_MM',NULL,1.6),
(116,N'CORES',NULL,1),
(117,N'MATERIAL',N'PVC',NULL),
(117,N'COLOR',N'紅色',NULL),
(117,N'LENGTH_M',NULL,100),
(117,N'WIRE_MM',NULL,2.0),
(118,N'MATERIAL',N'PVC',NULL),
(118,N'COLOR',N'白色',NULL),
(118,N'TEMPERATURE',NULL,950),
(118,N'LENGTH_M',NULL,200),
(118,N'WIRE_MM',NULL,1.6),
(118,N'CORES',NULL,1),
(119,N'MATERIAL',N'PVC',NULL),
(119,N'COLOR',N'白色',NULL),
(119,N'LENGTH_M',NULL,100),
(119,N'WIRE_MM',NULL,2.0),
(120,N'MATERIAL',N'PVC',NULL),
(120,N'VOLTAGE',NULL,600),
(120,N'LENGTH_M',NULL,100),
(120,N'AREA_MM2',NULL,3.5),
(121,N'TEMPERATURE',NULL,380),
(121,N'LENGTH_M',NULL,200),
(121,N'WIRE_MM',NULL,1.6),
(121,N'CORES',NULL,1),
(122,N'TEMPERATURE',NULL,950),
(122,N'LENGTH_M',NULL,100),
(122,N'AREA_MM2',NULL,5.5),
(122,N'CORES',NULL,1),
(123,N'MATERIAL',N'PVC',NULL),
(123,N'VOLTAGE',NULL,600),
(123,N'WIRE_MM',NULL,2.0),
(124,N'COLOR',N'黑色',NULL),
(124,N'TEMPERATURE',NULL,380),
(124,N'LENGTH_M',NULL,200),
(124,N'AREA_MM2',NULL,1.25),
(124,N'CORES',NULL,2),
(125,N'COLOR',N'黑色',NULL),
(125,N'TEMPERATURE',NULL,380),
(125,N'LENGTH_M',NULL,200),
(125,N'AREA_MM2',NULL,1.25),
(125,N'CORES',NULL,2),
(125,N'PAIRS',NULL,1),
(126,N'COLOR',N'黑色',NULL),
(126,N'AREA_MM2',NULL,1.25),
(126,N'CORES',NULL,2),
(127,N'COLOR',N'黑色',NULL),
(127,N'TEMPERATURE',NULL,380),
(127,N'AREA_MM2',NULL,1.25),
(127,N'CORES',NULL,2),
(127,N'PAIRS',NULL,1),
(128,N'COLOR',N'黑色',NULL),
(128,N'TEMPERATURE',NULL,950),
(128,N'LENGTH_M',NULL,200),
(128,N'AREA_MM2',NULL,3.5),
(128,N'CORES',NULL,1),
(129,N'COLOR',N'黑色',NULL),
(129,N'WIRE_MM',NULL,2),
(129,N'CORES',NULL,2),
(130,N'COLOR',N'黑色',NULL),
(130,N'TEMPERATURE',NULL,950),
(130,N'LENGTH_M',NULL,100),
(130,N'AREA_MM2',NULL,5.5),
(130,N'CORES',NULL,1),
(131,N'MATERIAL',N'PVC',NULL),
(131,N'COLOR',N'綠色',NULL),
(131,N'AREA_MM2',NULL,60),
(132,N'MATERIAL',N'PVC',NULL),
(132,N'COLOR',N'綠色',NULL),
(132,N'LENGTH_M',NULL,100),
(132,N'WIRE_MM',NULL,2.0),
(133,N'MATERIAL',N'PVC',NULL),
(133,N'COLOR',N'綠色',NULL),
(133,N'LENGTH_M',NULL,100),
(133,N'WIRE_MM',NULL,5.5),
(134,N'COLOR',N'紅色',NULL),
(134,N'TEMPERATURE',NULL,950),
(134,N'LENGTH_M',NULL,200),
(134,N'AREA_MM2',NULL,1.6),
(134,N'CORES',NULL,1),
(135,N'LENGTH_M',NULL,300),
(135,N'FORM',N'A+TCB+總地',NULL),
(136,N'COLOR',N'藍色',NULL),
(136,N'LENGTH_M',NULL,200),
(137,N'MATERIAL',N'金屬',NULL),
(137,N'PORT1_IN',NULL,2),
(137,N'LENGTH_M',NULL,50),
(138,N'MATERIAL',N'金屬',NULL),
(138,N'PORT1_IN',NULL,1),
(138,N'LENGTH_M',NULL,50),
(139,N'MATERIAL',N'金屬',NULL),
(139,N'PORT1_IN',NULL,1.25),
(139,N'LENGTH_M',NULL,50),
(140,N'MATERIAL',N'金屬',NULL),
(140,N'PORT1_IN',NULL,2.5),
(140,N'LENGTH_M',NULL,10),
(141,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(141,N'HOLE_IN',NULL,0.75),
(141,N'SIZE_CM',NULL,6),
(141,N'HOLES',NULL,3),
(142,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(142,N'HOLE_IN',NULL,0.75),
(142,N'SIZE_CM',NULL,5),
(142,N'HOLES',NULL,6),
(143,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(143,N'HOLE_IN',NULL,1),
(144,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(144,N'HOLE_IN',NULL,0.75),
(145,N'FINISH',N'熱浸鍍鋅',NULL),
(145,N'HOLE_IN',NULL,0.75),
(145,N'HOLES',NULL,3),
(145,N'FORM',N'1-Gang',NULL),
(146,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(146,N'HOLE_IN',NULL,0.75),
(146,N'SIZE_CM',NULL,8),
(147,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(147,N'SIZE_CM',NULL,8),
(148,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(148,N'HOLE_IN',NULL,0.5),
(148,N'SIZE_CM',NULL,6),
(149,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(149,N'PORT1_IN',NULL,6),
(150,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(150,N'PORT1_IN',NULL,6),
(151,N'MATERIAL',N'鑄鐵',NULL),
(151,N'ANGLE',NULL,90),
(151,N'PORT1_IN',NULL,2),
(152,N'MATERIAL',N'鑄鐵',NULL),
(152,N'ANGLE',NULL,90),
(152,N'PORT1_IN',NULL,1),
(153,N'PORT1_IN',NULL,3),
(154,N'PORT1_IN',NULL,4),
(155,N'PORT1_IN',NULL,6),
(156,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(156,N'PORT1_IN',NULL,1.25),
(157,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(157,N'PORT1_IN',NULL,4),
(158,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(158,N'PORT1_IN',NULL,2),
(159,N'MATERIAL',N'鑄鐵',NULL),
(159,N'PORT1_IN',NULL,1),
(160,N'PORT1_IN',NULL,2.5),
(161,N'PORT1_IN',NULL,1.25),
(162,N'FINISH',N'熱浸鍍鋅',NULL),
(162,N'PORT1_IN',NULL,5),
(163,N'FINISH',N'熱浸鍍鋅',NULL),
(163,N'PORT1_IN',NULL,4),
(164,N'PORT1_IN',NULL,6);
CREATE TABLE #Alias(ProductKey int NOT NULL,AliasName nvarchar(200) COLLATE Latin1_General_100_CI_AS_SC NOT NULL,PRIMARY KEY(ProductKey,AliasName));
INSERT #Alias VALUES
(1,N'ENT 1.5吋管接'),
(1,N'ENT 1吋管接'),
(1,N'ENT 4分管接'),
(1,N'ENT 6分管接'),
(1,N'ENT 管接'),
(4,N'白鐵 6分 90°彎頭'),
(5,N'葫蘆吊'),
(6,N'RSG 管保護蓋'),
(8,N'ENT 螺絲式盒接'),
(9,N'立布 (Nipple)'),
(15,N'防爆盒 三通'),
(16,N'防爆盒 四通'),
(18,N'防爆盒 雙開'),
(19,N'RSG 小S'),
(20,N'ENT 盒接'),
(21,N'PVC 橘管 45°彎頭'),
(22,N'PVC 末端塞頭'),
(23,N'PVC 管接'),
(25,N'PVC 模板塑膠彎頭'),
(26,N'橘色清潔蓋'),
(27,N'90°彎頭'),
(28,N'管接'),
(29,N'45°彎頭'),
(30,N'斜T'),
(31,N'正T'),
(32,N'45°清潔口'),
(35,N'PVC 三通'),
(37,N'白鐵45°彎頭'),
(38,N'白鐵大小頭'),
(39,N'白鐵三通'),
(41,N'鑄鐵三通／2''×1'''),
(42,N'網路線'),
(43,N'接電白鐵箱'),
(43,N'接電白鐵箱 1'),
(43,N'接電白鐵箱 2'),
(43,N'接電白鐵箱 3'),
(44,N'FRCV 950°C / 1.6mm × 1C'),
(45,N'PVC'),
(45,N'PVC 綠'),
(47,N'耐熱電纜 380°C'),
(48,N'FR-CV 950°C'),
(49,N'RoHS / 600V / 2.0mm'),
(50,N'HR-CV 380°C 遮蔽電纜'),
(51,N'HR-CV 380°C 遮蔽電纜'),
(52,N'HR / 2mm × 2C'),
(52,N'HR 1.25 mm² × 2C'),
(53,N'HR-CV 380°C 遮蔽電纜'),
(54,N'接地線 PVC'),
(55,N'AWM / UL 線'),
(56,N'雙隔電腦線'),
(58,N'白鐵八角盒／4分孔／6cm'),
(58,N'白鐵八角盒／5cm／6孔3分'),
(58,N'白鐵八角盒／6cm／3孔6分'),
(58,N'白鐵八角盒／6分孔／8cm深'),
(58,N'白鐵八角盒／6分／8cm'),
(59,N'白鐵單連盒／1吋'),
(59,N'白鐵單連盒／6分'),
(60,N'熱浸單連盒／6分3L'),
(61,N'白鐵八角盒／雙開口／8cm'),
(62,N'白鐵束環'),
(62,N'白鐵管束'),
(63,N'白鐵管束（CIP管）'),
(64,N'鑄鐵90度彎頭'),
(65,N'機械接頭'),
(66,N'白鐵 U 環'),
(67,N'正三通／鑄鐵'),
(69,N'雙層吊架（熱浸）');
BEGIN TRY
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRANSACTION;
 DECLARE @LockResult int;
 EXEC @LockResult=sys.sp_getapplock @Resource=N'GTec.660.DayuanOpening.04',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=15000;
 IF @LockResult<0 THROW 51661,N'Cannot acquire 660 data initialization lock.',1;
 -- Same resource as 659 Product Create; retain existing create concurrency protection.
 EXEC @LockResult=sys.sp_getapplock @Resource=N'GTec.Numbering.Product',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=15000;
 IF @LockResult<0 THROW 51661,N'Cannot acquire Product numbering lock.',1;
 IF OBJECT_ID(N'prd.ProductAlias',N'U') IS NULL THROW 51661,N'Execute 660_01 before 660_02.',1;
 IF (SELECT COUNT(*) FROM #Source)<>201 OR EXISTS(SELECT 1 FROM #Source WHERE Qty<=0 OR LEN(LTRIM(RTRIM(ProductName)))=0)
  THROW 51661,N'Expected 201 non-empty source rows with positive quantities.',1;
 IF EXISTS(SELECT BinCode FROM #Source WHERE BinCode IS NOT NULL GROUP BY BinCode HAVING COUNT(DISTINCT LocationCode)>1)
  THROW 51661,N'One BinCode maps to multiple Locations. Initialization stopped.',1;
 DECLARE @WarehouseId int,@TypeId int,@BatchId int;
 IF (SELECT COUNT(*) FROM inv.Warehouse WHERE WarehouseCode=N'WH-DY' AND IsActive=1)<>1
  THROW 51661,N'Expected one active WH-DY warehouse.',1;
 SELECT @WarehouseId=Id FROM inv.Warehouse WHERE WarehouseCode=N'WH-DY';
 IF (SELECT COUNT(*) FROM prd.ProductType WHERE TypeCode=N'MATERIAL' AND IsActive=1)<>1
  THROW 51661,N'Expected existing active MATERIAL product type.',1;
 SELECT @TypeId=Id FROM prd.ProductType WHERE TypeCode=N'MATERIAL';
 IF NOT EXISTS(SELECT 1 FROM cmn.CodeList WHERE CodeType=N'INV_RECEIPT_SOURCE_TYPE' AND Code=N'INITIAL' AND IsActive=1)
  THROW 51661,N'INITIAL receipt source is missing/inactive.',1;
 IF EXISTS(SELECT 1 FROM #Source s WHERE (SELECT COUNT(*) FROM inv.WarehouseLocation l WHERE l.LocationCode=s.LocationCode AND l.WarehouseId=@WarehouseId AND l.LocationType=N'Level' AND l.IsActive=1)<>1)
  THROW 51661,N'Source LocationCode is missing, ambiguous, inactive or not a WH-DY Level.',1;
 UPDATE s SET LocationId=l.Id FROM #Source s JOIN inv.WarehouseLocation l ON l.LocationCode=s.LocationCode AND l.WarehouseId=@WarehouseId;
 IF EXISTS(SELECT 1 FROM #Source s WHERE s.BinCode IS NOT NULL AND (SELECT COUNT(*) FROM inv.WarehouseBin b WHERE b.BinCode=s.BinCode)<>1)
  THROW 51661,N'Expected an existing unique WarehouseBin; no new bins are created.',1;
 UPDATE s SET BinId=b.Id FROM #Source s JOIN inv.WarehouseBin b ON b.BinCode=s.BinCode;
 IF EXISTS(SELECT 1 FROM #Source s JOIN inv.WarehouseBin b ON b.Id=s.BinId WHERE b.IsActive=0 OR b.Status NOT IN(N'Unassigned',N'Active') OR
  (b.Status=N'Unassigned' AND b.CurrentWarehouseLocationId IS NOT NULL) OR (b.Status=N'Active' AND (b.CurrentWarehouseLocationId IS NULL OR b.CurrentWarehouseLocationId<>s.LocationId)))
  THROW 51661,N'Used bin is retired/inactive/in transit or already at a different Level. No automatic move/reactivation.',1;
 IF EXISTS(SELECT 1 FROM inv.OpeningBalanceBatch WITH(UPDLOCK,HOLDLOCK) WHERE WarehouseId=@WarehouseId AND BatchType=N'INITIAL' AND Status=N'Posted')
  THROW 51661,N'WH-DY already has a posted INITIAL balance. Never initialize twice.',1;
 IF (SELECT COUNT(*) FROM inv.OpeningBalanceBatch WHERE BatchCode=@BatchCode)>1
  THROW 51661,N'Ambiguous opening batch code.',1;
 SELECT @BatchId=Id FROM inv.OpeningBalanceBatch WITH(UPDLOCK,HOLDLOCK) WHERE BatchCode=@BatchCode;
 IF @BatchId IS NOT NULL
 BEGIN
  IF NOT EXISTS(SELECT 1 FROM inv.OpeningBalanceBatch WHERE Id=@BatchId AND WarehouseId=@WarehouseId AND BatchType=N'INITIAL' AND Status=N'Draft' AND CreatedBy=@Actor)
   THROW 51661,N'Existing 660 batch is no longer an untouched Draft. Stop; do not overwrite workflow progress.',1;
  IF EXISTS(SELECT 1 FROM inv.InventoryTransaction WHERE OpeningBalanceBatchId=@BatchId)
   THROW 51661,N'Existing 660 batch has ledger entries. Rerun blocked.',1;
  IF (SELECT COUNT(*) FROM inv.OpeningBalanceItem WHERE OpeningBalanceBatchId=@BatchId)<>201
   OR EXISTS(SELECT 1 FROM #Source s WHERE (SELECT COUNT(*) FROM inv.OpeningBalanceItem i WHERE i.OpeningBalanceBatchId=@BatchId
    AND i.SourceDescription=s.SourceDescription AND i.WarehouseLocationId=s.LocationId AND ISNULL(i.BinId,0)=ISNULL(s.BinId,0)
    AND i.WarehouseId=@WarehouseId AND i.AvailableQuantity=s.Qty AND i.PendingInspectionQuantity=0 AND i.DamagedQuantity=0 AND i.ScrapQuantity=0
    AND i.InventoryLotId IS NULL AND i.Status=CASE WHEN s.ReviewReason IS NULL THEN N'Draft' ELSE N'PendingReview' END
    AND ((s.SkuKey IS NULL AND i.ProductSkuId IS NULL) OR (s.SkuKey IS NOT NULL AND EXISTS(
     SELECT 1 FROM prd.ProductSku sk JOIN prd.Product p ON p.Id=sk.ProductId JOIN cmn.Unit u ON u.Id=sk.BaseUnitId
     LEFT JOIN prd.Brand b ON b.Id=p.ProductBrandId WHERE sk.Id=i.ProductSkuId AND p.ProductName=s.ProductName AND ISNULL(b.BrandName,N'')=ISNULL(s.BrandName,N'') AND u.UnitCode=s.UnitCode))))<>1)
   THROW 51661,N'Existing Draft differs from source or has been edited/reviewed. No automatic reset.',1;
  COMMIT;
  SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
  SELECT @BatchId AS ExistingDraftBatchId,N'Unchanged 201-row Draft already exists; no data written.' AS Result;
  RETURN;
 END;
 IF EXISTS(SELECT 1 FROM inv.OpeningBalanceBatch WHERE WarehouseId=@WarehouseId AND BatchType=N'INITIAL' AND Status<>N'Cancelled')
  THROW 51661,N'Another INITIAL workflow already exists for WH-DY; resolve it before seeding.',1;
 IF EXISTS(SELECT 1 FROM inv.InventoryBalance v JOIN #Source s ON s.BinId=v.BinId WHERE v.Quantity<>0)
  THROW 51661,N'A used bin already contains inventory. Initialization cannot change occupied bins.',1;
 -- 660 shape guard BEGIN: check only; never repairs existing schema.
 IF EXISTS(SELECT 1 FROM (VALUES
(N'cmn.CodeList',N'Id',N'int',-1,0,-1,-1),
(N'cmn.CodeList',N'CodeType',N'nvarchar',100,0,-1,-1),
(N'cmn.CodeList',N'CodeGroup',N'nvarchar',100,1,-1,-1),
(N'cmn.CodeList',N'Code',N'nvarchar',100,0,-1,-1),
(N'cmn.CodeList',N'Name',N'nvarchar',200,0,-1,-1),
(N'cmn.CodeList',N'Description',N'nvarchar',510,1,-1,-1),
(N'cmn.CodeList',N'SortOrder',N'int',-1,0,-1,-1),
(N'cmn.CodeList',N'IsActive',N'bit',-1,0,-1,-1),
(N'cmn.CodeList',N'CreatedBy',N'bigint',-1,1,-1,-1),
(N'cmn.CodeList',N'CreatedDate',N'datetime2',-1,0,-1,7),
(N'cmn.CodeList',N'LastModifiedBy',N'bigint',-1,1,-1,-1),
(N'cmn.CodeList',N'LastModifiedDate',N'datetime2',-1,1,-1,7),
(N'cmn.Unit',N'Id',N'int',-1,0,-1,-1),
(N'cmn.Unit',N'UnitCode',N'nvarchar',40,0,-1,-1),
(N'cmn.Unit',N'UnitName',N'nvarchar',100,0,-1,-1),
(N'cmn.Unit',N'IsActive',N'bit',-1,0,-1,-1),
(N'cmn.Unit',N'DisplaySymbol',N'nvarchar',100,1,-1,-1),
(N'cmn.Unit',N'Category',N'nvarchar',60,1,-1,-1),
(N'cmn.Unit',N'Aliases',N'nvarchar',2000,1,-1,-1),
(N'cmn.Unit',N'IsAutoCreated',N'bit',-1,0,-1,-1),
(N'cmn.Unit',N'OriginalValue',N'nvarchar',200,1,-1,-1),
(N'cmn.Unit',N'CreatedSource',N'nvarchar',100,1,-1,-1),
(N'cmn.Unit',N'FirstSeenAt',N'datetime2',-1,1,-1,7),
(N'cmn.Unit',N'FirstSeenProjectId',N'int',-1,1,-1,-1),
(N'cmn.Unit',N'SortOrder',N'int',-1,0,-1,-1),
(N'cmn.Unit',N'CreatedAt',N'datetime2',-1,0,-1,7),
(N'cmn.Unit',N'UpdatedAt',N'datetime2',-1,1,-1,7),
(N'inv.InventoryBalance',N'Id',N'int',-1,0,-1,-1),
(N'inv.InventoryBalance',N'ProductSkuId',N'int',-1,0,-1,-1),
(N'inv.InventoryBalance',N'WarehouseLocationId',N'int',-1,0,-1,-1),
(N'inv.InventoryBalance',N'InventoryLotId',N'int',-1,0,-1,-1),
(N'inv.InventoryBalance',N'InventoryStatus',N'nvarchar',60,0,-1,-1),
(N'inv.InventoryBalance',N'Quantity',N'decimal',-1,0,18,4),
(N'inv.InventoryBalance',N'RowVersion',N'timestamp',-1,0,-1,-1),
(N'inv.InventoryBalance',N'CreatedAt',N'datetime2',-1,0,-1,7),
(N'inv.InventoryBalance',N'CreatedBy',N'nvarchar',900,1,-1,-1),
(N'inv.InventoryBalance',N'UpdatedAt',N'datetime2',-1,1,-1,7),
(N'inv.InventoryBalance',N'UpdatedBy',N'nvarchar',900,1,-1,-1),
(N'inv.InventoryBalance',N'BinId',N'int',-1,1,-1,-1),
(N'inv.InventoryTransaction',N'Id',N'int',-1,0,-1,-1),
(N'inv.InventoryTransaction',N'ProductSkuId',N'int',-1,0,-1,-1),
(N'inv.InventoryTransaction',N'WarehouseLocationId',N'int',-1,0,-1,-1),
(N'inv.InventoryTransaction',N'InventoryLotId',N'int',-1,0,-1,-1),
(N'inv.InventoryTransaction',N'InventoryStatus',N'nvarchar',60,0,-1,-1),
(N'inv.InventoryTransaction',N'TransactionType',N'nvarchar',60,0,-1,-1),
(N'inv.InventoryTransaction',N'Quantity',N'decimal',-1,0,18,4),
(N'inv.InventoryTransaction',N'UnitCost',N'decimal',-1,1,18,4),
(N'inv.InventoryTransaction',N'OccurredAt',N'datetime2',-1,0,-1,7),
(N'inv.InventoryTransaction',N'OpeningBalanceBatchId',N'int',-1,1,-1,-1),
(N'inv.InventoryTransaction',N'OpeningBalanceItemId',N'int',-1,1,-1,-1),
(N'inv.InventoryTransaction',N'ReversalOfTransactionId',N'int',-1,1,-1,-1),
(N'inv.InventoryTransaction',N'Remarks',N'nvarchar',2000,1,-1,-1),
(N'inv.InventoryTransaction',N'CreatedAt',N'datetime2',-1,0,-1,7),
(N'inv.InventoryTransaction',N'CreatedBy',N'nvarchar',900,1,-1,-1),
(N'inv.InventoryTransaction',N'BinId',N'int',-1,1,-1,-1),
(N'inv.OpeningBalanceBatch',N'Id',N'int',-1,0,-1,-1),
(N'inv.OpeningBalanceBatch',N'WarehouseId',N'int',-1,0,-1,-1),
(N'inv.OpeningBalanceBatch',N'BatchCode',N'nvarchar',160,0,-1,-1),
(N'inv.OpeningBalanceBatch',N'BatchName',N'nvarchar',400,0,-1,-1),
(N'inv.OpeningBalanceBatch',N'BatchType',N'nvarchar',40,0,-1,-1),
(N'inv.OpeningBalanceBatch',N'Status',N'nvarchar',40,0,-1,-1),
(N'inv.OpeningBalanceBatch',N'OpeningDate',N'datetime2',-1,0,-1,7),
(N'inv.OpeningBalanceBatch',N'PostedAt',N'datetime2',-1,1,-1,7),
(N'inv.OpeningBalanceBatch',N'PostedBy',N'nvarchar',900,1,-1,-1),
(N'inv.OpeningBalanceBatch',N'Remarks',N'nvarchar',2000,1,-1,-1),
(N'inv.OpeningBalanceBatch',N'RowVersion',N'timestamp',-1,0,-1,-1),
(N'inv.OpeningBalanceBatch',N'CreatedAt',N'datetime2',-1,0,-1,7),
(N'inv.OpeningBalanceBatch',N'CreatedBy',N'nvarchar',900,1,-1,-1),
(N'inv.OpeningBalanceBatch',N'UpdatedAt',N'datetime2',-1,1,-1,7),
(N'inv.OpeningBalanceBatch',N'UpdatedBy',N'nvarchar',900,1,-1,-1),
(N'inv.OpeningBalanceItem',N'Id',N'int',-1,0,-1,-1),
(N'inv.OpeningBalanceItem',N'OpeningBalanceBatchId',N'int',-1,0,-1,-1),
(N'inv.OpeningBalanceItem',N'WarehouseId',N'int',-1,0,-1,-1),
(N'inv.OpeningBalanceItem',N'ProductSkuId',N'int',-1,1,-1,-1),
(N'inv.OpeningBalanceItem',N'WarehouseLocationId',N'int',-1,1,-1,-1),
(N'inv.OpeningBalanceItem',N'InventoryLotId',N'int',-1,1,-1,-1),
(N'inv.OpeningBalanceItem',N'SerialNumber',N'nvarchar',200,1,-1,-1),
(N'inv.OpeningBalanceItem',N'SourceDescription',N'nvarchar',2000,1,-1,-1),
(N'inv.OpeningBalanceItem',N'Status',N'nvarchar',40,0,-1,-1),
(N'inv.OpeningBalanceItem',N'ValidationStatus',N'nvarchar',40,0,-1,-1),
(N'inv.OpeningBalanceItem',N'ValidationMessage',N'nvarchar',2000,1,-1,-1),
(N'inv.OpeningBalanceItem',N'AvailableQuantity',N'decimal',-1,0,18,4),
(N'inv.OpeningBalanceItem',N'PendingInspectionQuantity',N'decimal',-1,0,18,4),
(N'inv.OpeningBalanceItem',N'DamagedQuantity',N'decimal',-1,0,18,4),
(N'inv.OpeningBalanceItem',N'ScrapQuantity',N'decimal',-1,0,18,4),
(N'inv.OpeningBalanceItem',N'UnitCost',N'decimal',-1,1,18,4),
(N'inv.OpeningBalanceItem',N'RowVersion',N'timestamp',-1,0,-1,-1),
(N'inv.OpeningBalanceItem',N'CreatedAt',N'datetime2',-1,0,-1,7),
(N'inv.OpeningBalanceItem',N'CreatedBy',N'nvarchar',900,1,-1,-1),
(N'inv.OpeningBalanceItem',N'UpdatedAt',N'datetime2',-1,1,-1,7),
(N'inv.OpeningBalanceItem',N'UpdatedBy',N'nvarchar',900,1,-1,-1),
(N'inv.OpeningBalanceItem',N'BinId',N'int',-1,1,-1,-1),
(N'inv.Warehouse',N'Id',N'int',-1,0,-1,-1),
(N'inv.Warehouse',N'WarehouseCode',N'nvarchar',60,0,-1,-1),
(N'inv.Warehouse',N'WarehouseName',N'nvarchar',300,0,-1,-1),
(N'inv.Warehouse',N'IsActive',N'bit',-1,0,-1,-1),
(N'inv.Warehouse',N'CreatedAt',N'datetime2',-1,0,-1,7),
(N'inv.Warehouse',N'CreatedBy',N'nvarchar',900,1,-1,-1),
(N'inv.Warehouse',N'UpdatedAt',N'datetime2',-1,1,-1,7),
(N'inv.Warehouse',N'UpdatedBy',N'nvarchar',900,1,-1,-1),
(N'inv.WarehouseBin',N'Id',N'int',-1,0,-1,-1),
(N'inv.WarehouseBin',N'BinCode',N'nvarchar',160,0,-1,-1),
(N'inv.WarehouseBin',N'BinName',N'nvarchar',300,1,-1,-1),
(N'inv.WarehouseBin',N'CurrentWarehouseLocationId',N'int',-1,1,-1,-1),
(N'inv.WarehouseBin',N'Status',N'nvarchar',40,0,-1,-1),
(N'inv.WarehouseBin',N'IsActive',N'bit',-1,0,-1,-1),
(N'inv.WarehouseBin',N'CreatedAt',N'datetime2',-1,0,-1,7),
(N'inv.WarehouseBin',N'CreatedBy',N'nvarchar',900,1,-1,-1),
(N'inv.WarehouseBin',N'UpdatedAt',N'datetime2',-1,1,-1,7),
(N'inv.WarehouseBin',N'UpdatedBy',N'nvarchar',900,1,-1,-1),
(N'inv.WarehouseBin',N'RowVersion',N'timestamp',-1,0,-1,-1),
(N'inv.WarehouseBinMovement',N'Id',N'int',-1,0,-1,-1),
(N'inv.WarehouseBinMovement',N'BinId',N'int',-1,0,-1,-1),
(N'inv.WarehouseBinMovement',N'FromWarehouseLocationId',N'int',-1,1,-1,-1),
(N'inv.WarehouseBinMovement',N'ToWarehouseLocationId',N'int',-1,1,-1,-1),
(N'inv.WarehouseBinMovement',N'MovedAt',N'datetime2',-1,0,-1,7),
(N'inv.WarehouseBinMovement',N'MovedBy',N'nvarchar',900,1,-1,-1),
(N'inv.WarehouseBinMovement',N'Reason',N'nvarchar',2000,0,-1,-1),
(N'inv.WarehouseBinMovement',N'Remark',N'nvarchar',2000,1,-1,-1),
(N'inv.WarehouseBinMovement',N'OperationId',N'nvarchar',128,1,-1,-1),
(N'inv.WarehouseBinMovement',N'CreatedAt',N'datetime2',-1,0,-1,7),
(N'inv.WarehouseBinMovement',N'CreatedBy',N'nvarchar',900,1,-1,-1),
(N'inv.WarehouseLocation',N'Id',N'int',-1,0,-1,-1),
(N'inv.WarehouseLocation',N'WarehouseId',N'int',-1,0,-1,-1),
(N'inv.WarehouseLocation',N'ParentLocationId',N'int',-1,1,-1,-1),
(N'inv.WarehouseLocation',N'LocationType',N'nvarchar',40,0,-1,-1),
(N'inv.WarehouseLocation',N'SegmentCode',N'nvarchar',60,0,-1,-1),
(N'inv.WarehouseLocation',N'LocationCode',N'nvarchar',300,0,-1,-1),
(N'inv.WarehouseLocation',N'LocationName',N'nvarchar',300,0,-1,-1),
(N'inv.WarehouseLocation',N'IsActive',N'bit',-1,0,-1,-1),
(N'inv.WarehouseLocation',N'CreatedAt',N'datetime2',-1,0,-1,7),
(N'inv.WarehouseLocation',N'CreatedBy',N'nvarchar',900,1,-1,-1),
(N'inv.WarehouseLocation',N'UpdatedAt',N'datetime2',-1,1,-1,7),
(N'inv.WarehouseLocation',N'UpdatedBy',N'nvarchar',900,1,-1,-1),
(N'prd.Brand',N'Id',N'int',-1,0,-1,-1),
(N'prd.Brand',N'BrandCode',N'nvarchar',60,0,-1,-1),
(N'prd.Brand',N'BrandName',N'nvarchar',300,0,-1,-1),
(N'prd.Brand',N'Description',N'nvarchar',1000,1,-1,-1),
(N'prd.Brand',N'Website',N'nvarchar',1000,1,-1,-1),
(N'prd.Brand',N'SortOrder',N'int',-1,0,-1,-1),
(N'prd.Brand',N'IsActive',N'bit',-1,0,-1,-1),
(N'prd.Brand',N'CreatedAt',N'datetime2',-1,0,-1,7),
(N'prd.Brand',N'UpdatedAt',N'datetime2',-1,1,-1,7),
(N'prd.CategoryAttribute',N'ProductCategoryId',N'int',-1,0,-1,-1),
(N'prd.CategoryAttribute',N'ProductAttributeId',N'int',-1,0,-1,-1),
(N'prd.CategoryAttribute',N'IsRequired',N'bit',-1,0,-1,-1),
(N'prd.CategoryAttribute',N'IsSkuAttribute',N'bit',-1,0,-1,-1),
(N'prd.CategoryAttribute',N'SortOrder',N'int',-1,0,-1,-1),
(N'prd.Product',N'Id',N'int',-1,0,-1,-1),
(N'prd.Product',N'ProductCode',N'nvarchar',100,0,-1,-1),
(N'prd.Product',N'ProductName',N'nvarchar',400,0,-1,-1),
(N'prd.Product',N'ProductTypeId',N'int',-1,0,-1,-1),
(N'prd.Product',N'ProductCategoryId',N'int',-1,0,-1,-1),
(N'prd.Product',N'ProductBrandId',N'int',-1,1,-1,-1),
(N'prd.Product',N'BaseUnitId',N'int',-1,0,-1,-1),
(N'prd.Product',N'ModelNumber',N'nvarchar',200,1,-1,-1),
(N'prd.Product',N'ManufacturerPartNumber',N'nvarchar',200,1,-1,-1),
(N'prd.Product',N'ShortDescription',N'nvarchar',1000,1,-1,-1),
(N'prd.Product',N'Description',N'nvarchar',8000,1,-1,-1),
(N'prd.Product',N'SpecificationSummary',N'nvarchar',2000,1,-1,-1),
(N'prd.Product',N'IsActive',N'bit',-1,0,-1,-1),
(N'prd.Product',N'CreatedAt',N'datetime2',-1,0,-1,7),
(N'prd.Product',N'CreatedBy',N'nvarchar',900,1,-1,-1),
(N'prd.Product',N'UpdatedAt',N'datetime2',-1,1,-1,7),
(N'prd.Product',N'UpdatedBy',N'nvarchar',900,1,-1,-1),
(N'prd.ProductAlias',N'Id',N'int',-1,0,-1,-1),
(N'prd.ProductAlias',N'ProductId',N'int',-1,0,-1,-1),
(N'prd.ProductAlias',N'AliasName',N'nvarchar',400,0,-1,-1),
(N'prd.ProductAlias',N'AliasType',N'nvarchar',60,0,-1,-1),
(N'prd.ProductAlias',N'IsActive',N'bit',-1,0,-1,-1),
(N'prd.ProductAlias',N'CreatedAt',N'datetime2',-1,0,-1,7),
(N'prd.ProductAlias',N'UpdatedAt',N'datetime2',-1,1,-1,7),
(N'prd.ProductAttribute',N'Id',N'int',-1,0,-1,-1),
(N'prd.ProductAttribute',N'AttributeCode',N'nvarchar',100,0,-1,-1),
(N'prd.ProductAttribute',N'AttributeName',N'nvarchar',200,0,-1,-1),
(N'prd.ProductAttribute',N'DataType',N'nvarchar',40,0,-1,-1),
(N'prd.ProductAttribute',N'UnitId',N'int',-1,1,-1,-1),
(N'prd.ProductAttribute',N'IsFilterable',N'bit',-1,0,-1,-1),
(N'prd.ProductAttribute',N'IsComparable',N'bit',-1,0,-1,-1),
(N'prd.ProductAttribute',N'SortOrder',N'int',-1,0,-1,-1),
(N'prd.ProductAttribute',N'IsActive',N'bit',-1,0,-1,-1),
(N'prd.ProductAttributeValue',N'Id',N'bigint',-1,0,-1,-1),
(N'prd.ProductAttributeValue',N'ProductId',N'int',-1,0,-1,-1),
(N'prd.ProductAttributeValue',N'ProductSkuId',N'int',-1,1,-1,-1),
(N'prd.ProductAttributeValue',N'ProductAttributeId',N'int',-1,0,-1,-1),
(N'prd.ProductAttributeValue',N'ValueText',N'nvarchar',2000,1,-1,-1),
(N'prd.ProductAttributeValue',N'ValueNumber',N'decimal',-1,1,18,6),
(N'prd.ProductAttributeValue',N'ValueBoolean',N'bit',-1,1,-1,-1),
(N'prd.ProductAttributeValue',N'ValueDate',N'datetime2',-1,1,-1,7),
(N'prd.ProductCategory',N'Id',N'int',-1,0,-1,-1),
(N'prd.ProductCategory',N'CategoryCode',N'nvarchar',100,0,-1,-1),
(N'prd.ProductCategory',N'CategoryName',N'nvarchar',300,0,-1,-1),
(N'prd.ProductCategory',N'ProductTypeId',N'int',-1,0,-1,-1),
(N'prd.ProductCategory',N'ParentCategoryId',N'int',-1,1,-1,-1),
(N'prd.ProductCategory',N'Description',N'nvarchar',1000,1,-1,-1),
(N'prd.ProductCategory',N'SortOrder',N'int',-1,0,-1,-1),
(N'prd.ProductCategory',N'IsActive',N'bit',-1,0,-1,-1),
(N'prd.ProductCategory',N'CreatedAt',N'datetime2',-1,0,-1,7),
(N'prd.ProductCategory',N'UpdatedAt',N'datetime2',-1,1,-1,7),
(N'prd.ProductInternalProfile',N'ProductId',N'int',-1,0,-1,-1),
(N'prd.ProductInternalProfile',N'IsPurchasable',N'bit',-1,0,-1,-1),
(N'prd.ProductInternalProfile',N'IsStockItem',N'bit',-1,0,-1,-1),
(N'prd.ProductInternalProfile',N'IsAssetItem',N'bit',-1,0,-1,-1),
(N'prd.ProductInternalProfile',N'IsSerialManaged',N'bit',-1,0,-1,-1),
(N'prd.ProductInternalProfile',N'IsBatchManaged',N'bit',-1,0,-1,-1),
(N'prd.ProductInternalProfile',N'SafetyStockLevel',N'decimal',-1,1,18,4),
(N'prd.ProductInternalProfile',N'CostCalculationMethod',N'nvarchar',60,1,-1,-1),
(N'prd.ProductInternalProfile',N'StandardCost',N'decimal',-1,1,18,4),
(N'prd.ProductInternalProfile',N'CreatedAt',N'datetime2',-1,0,-1,7),
(N'prd.ProductInternalProfile',N'UpdatedAt',N'datetime2',-1,1,-1,7),
(N'prd.ProductSku',N'Id',N'int',-1,0,-1,-1),
(N'prd.ProductSku',N'ProductId',N'int',-1,0,-1,-1),
(N'prd.ProductSku',N'SkuCode',N'nvarchar',160,0,-1,-1),
(N'prd.ProductSku',N'SkuName',N'nvarchar',400,1,-1,-1),
(N'prd.ProductSku',N'Barcode',N'nvarchar',200,1,-1,-1),
(N'prd.ProductSku',N'ManufacturerPartNumber',N'nvarchar',200,1,-1,-1),
(N'prd.ProductSku',N'BaseUnitId',N'int',-1,0,-1,-1),
(N'prd.ProductSku',N'PurchaseUnitId',N'int',-1,1,-1,-1),
(N'prd.ProductSku',N'SalesUnitId',N'int',-1,1,-1,-1),
(N'prd.ProductSku',N'IsDefault',N'bit',-1,0,-1,-1),
(N'prd.ProductSku',N'IsActive',N'bit',-1,0,-1,-1),
(N'prd.ProductSku',N'CreatedAt',N'datetime2',-1,0,-1,7),
(N'prd.ProductSku',N'UpdatedAt',N'datetime2',-1,1,-1,7),
(N'prd.ProductType',N'Id',N'int',-1,0,-1,-1),
(N'prd.ProductType',N'TypeCode',N'nvarchar',60,0,-1,-1),
(N'prd.ProductType',N'TypeName',N'nvarchar',200,0,-1,-1),
(N'prd.ProductType',N'Description',N'nvarchar',1000,1,-1,-1),
(N'prd.ProductType',N'AllowsStock',N'bit',-1,0,-1,-1),
(N'prd.ProductType',N'AllowsAssetConversion',N'bit',-1,0,-1,-1),
(N'prd.ProductType',N'AllowsSerialTracking',N'bit',-1,0,-1,-1),
(N'prd.ProductType',N'AllowsBatchTracking',N'bit',-1,0,-1,-1),
(N'prd.ProductType',N'SortOrder',N'int',-1,0,-1,-1),
(N'prd.ProductType',N'IsActive',N'bit',-1,0,-1,-1),
(N'prd.ProductType',N'CreatedAt',N'datetime2',-1,0,-1,7),
(N'prd.ProductType',N'UpdatedAt',N'datetime2',-1,1,-1,7)
 ) e(t,c,typ,maxlen,nullable,p,sc)
 LEFT JOIN sys.columns c ON c.object_id=OBJECT_ID(e.t,N'U') AND c.name=e.c
 WHERE c.column_id IS NULL OR TYPE_NAME(c.user_type_id)<>e.typ OR c.is_nullable<>e.nullable
  OR (e.maxlen<>-1 AND c.max_length<>e.maxlen) OR (e.p<>-1 AND c.precision<>e.p) OR (e.sc<>-1 AND c.scale<>e.sc))
 THROW 51661,N'Deployment schema differs from supplied 659 schema; no data written. Review columns/types/nullability.',1;
 -- 660 shape guard END
 -- Reuse known units, seed only absent units explicitly needed by source attributes.
 IF EXISTS(SELECT 1 FROM #Unit s JOIN cmn.Unit u ON u.UnitCode=s.Code WHERE u.IsActive=0 OR u.UnitName<>s.Name OR ISNULL(u.DisplaySymbol,N'')<>s.Symbol)
  THROW 51661,N'Existing unit semantics differ; no silent redefinition.',1;
 INSERT cmn.Unit(UnitCode,UnitName,DisplaySymbol,Category,Aliases,IsAutoCreated,CreatedSource,SortOrder,IsActive,CreatedAt)
 SELECT s.Code,s.Name,s.Symbol,s.Category,s.Name,0,N'660-DayuanOpening',0,1,@Now FROM #Unit s WHERE NOT EXISTS(SELECT 1 FROM cmn.Unit u WHERE u.UnitCode=s.Code);
 IF EXISTS(SELECT 1 FROM #Source s WHERE (SELECT COUNT(*) FROM cmn.Unit u WHERE u.UnitCode=s.UnitCode AND u.IsActive=1)<>1)
  THROW 51661,N'Expected SKU base unit missing or inactive.',1;
 UPDATE s SET UnitId=u.Id FROM #Source s JOIN cmn.Unit u ON u.UnitCode=s.UnitCode;
 -- Parent categories first; preserve existing natural keys only if their meaning agrees.
 IF EXISTS(SELECT 1 FROM #Category s JOIN prd.ProductCategory c ON c.CategoryCode=s.Code
  LEFT JOIN prd.ProductCategory p ON p.Id=c.ParentCategoryId
  WHERE c.CategoryName<>s.Name OR c.ProductTypeId<>@TypeId OR c.IsActive=0 OR ISNULL(p.CategoryCode,N'')<>ISNULL(s.ParentCode,N''))
  THROW 51661,N'Existing category has different name/type/parent/status.',1;
 INSERT prd.ProductCategory(CategoryCode,CategoryName,ProductTypeId,ParentCategoryId,SortOrder,IsActive,CreatedAt)
 SELECT s.Code,s.Name,@TypeId,NULL,s.SortOrder,1,@Now FROM #Category s WHERE s.ParentCode IS NULL AND NOT EXISTS(SELECT 1 FROM prd.ProductCategory c WHERE c.CategoryCode=s.Code);
 INSERT prd.ProductCategory(CategoryCode,CategoryName,ProductTypeId,ParentCategoryId,SortOrder,IsActive,CreatedAt)
 SELECT s.Code,s.Name,@TypeId,p.Id,s.SortOrder,1,@Now FROM #Category s JOIN prd.ProductCategory p ON p.CategoryCode=s.ParentCode
 WHERE NOT EXISTS(SELECT 1 FROM prd.ProductCategory c WHERE c.CategoryCode=s.Code);
 IF EXISTS(SELECT s.BrandName FROM #Source s JOIN prd.Brand b ON LTRIM(RTRIM(b.BrandName))=s.BrandName WHERE s.BrandName IS NOT NULL GROUP BY s.BrandName HAVING COUNT(DISTINCT b.Id)>1)
  THROW 51661,N'Brand name is ambiguous.',1;
 IF EXISTS(SELECT 1 FROM #Source s JOIN prd.Brand b ON LTRIM(RTRIM(b.BrandName))=s.BrandName WHERE b.IsActive=0)
  THROW 51661,N'Existing source brand is inactive.',1;
 -- Stable brand seed codes, never use Excel line numbers as entity keys.
 IF EXISTS(SELECT 1 FROM (VALUES(N'DY-SHENTAI',N'伸泰'),(N'DY-LIANMI',N'連米'),(N'DY-NANYA',N'南亞')) s(c,n)
  JOIN prd.Brand b ON b.BrandCode=s.c WHERE b.BrandName<>s.n)
  THROW 51661,N'Brand seed code collision.',1;
 INSERT prd.Brand(BrandCode,BrandName,SortOrder,IsActive,CreatedAt)
 SELECT v.c,v.n,0,1,@Now FROM (VALUES(N'DY-SHENTAI',N'伸泰'),(N'DY-LIANMI',N'連米'),(N'DY-NANYA',N'南亞')) v(c,n)
 WHERE EXISTS(SELECT 1 FROM #Source WHERE BrandName=v.n) AND NOT EXISTS(SELECT 1 FROM prd.Brand WHERE LTRIM(RTRIM(BrandName))=v.n);
 -- Attribute units must be available; numeric precision remains decimal(18,6).
 IF EXISTS(SELECT 1 FROM #Attribute s LEFT JOIN cmn.Unit u ON u.UnitCode=s.UnitCode WHERE s.UnitCode IS NOT NULL AND (u.Id IS NULL OR u.IsActive=0))
  THROW 51661,N'Attribute unit missing.',1;
 IF EXISTS(SELECT 1 FROM #Attribute s JOIN prd.ProductAttribute a ON a.AttributeCode=s.Code LEFT JOIN cmn.Unit u ON u.Id=a.UnitId
  WHERE a.AttributeName<>s.Name OR a.DataType<>s.DataType OR ISNULL(u.UnitCode,N'')<>ISNULL(s.UnitCode,N'') OR a.IsActive=0)
  THROW 51661,N'Existing attribute has incompatible type/unit/name/status.',1;
 INSERT prd.ProductAttribute(AttributeCode,AttributeName,DataType,UnitId,IsFilterable,IsComparable,SortOrder,IsActive)
 SELECT s.Code,s.Name,s.DataType,u.Id,1,1,s.SortOrder,1 FROM #Attribute s LEFT JOIN cmn.Unit u ON u.UnitCode=s.UnitCode
 WHERE NOT EXISTS(SELECT 1 FROM prd.ProductAttribute a WHERE a.AttributeCode=s.Code);
 SELECT DISTINCT c.Id AS CategoryId,a.Id AS AttributeId,a.SortOrder INTO #CategoryAttribute
 FROM #Source s JOIN #Value v ON v.SkuKey=s.SkuKey JOIN prd.ProductCategory c ON c.CategoryCode=s.CategoryCode JOIN prd.ProductAttribute a ON a.AttributeCode=v.AttributeCode;
 IF EXISTS(SELECT 1 FROM #CategoryAttribute s JOIN prd.CategoryAttribute ca ON ca.ProductCategoryId=s.CategoryId AND ca.ProductAttributeId=s.AttributeId WHERE ca.IsRequired<>0 OR ca.IsSkuAttribute<>1)
  THROW 51661,N'Existing CategoryAttribute flags differ; no silent workflow change.',1;
 INSERT prd.CategoryAttribute(ProductCategoryId,ProductAttributeId,IsRequired,IsSkuAttribute,SortOrder)
 SELECT s.CategoryId,s.AttributeId,0,1,s.SortOrder FROM #CategoryAttribute s WHERE NOT EXISTS(SELECT 1 FROM prd.CategoryAttribute ca WHERE ca.ProductCategoryId=s.CategoryId AND ca.ProductAttributeId=s.AttributeId);
 -- All optional due to genuine incomplete field evidence; populated attributes participate in SKU identity.
 DECLARE @ProductKey int,@ProductName nvarchar(200),@BrandName nvarchar(150),@CategoryCode nvarchar(50),@UnitId int,@ProductId int,@BrandId int,@CategoryId int,@ProductCode nvarchar(50),@NextNo int;
 DECLARE products CURSOR LOCAL FAST_FORWARD FOR SELECT DISTINCT ProductKey,ProductName,BrandName,CategoryCode FROM #Source ORDER BY ProductKey;
 OPEN products;
 FETCH NEXT FROM products INTO @ProductKey,@ProductName,@BrandName,@CategoryCode;
 WHILE @@FETCH_STATUS=0
 BEGIN
  SET @ProductId=NULL;SET @BrandId=NULL;
  SELECT @BrandId=Id FROM prd.Brand WHERE LTRIM(RTRIM(BrandName))=@BrandName;
  SELECT @CategoryId=Id FROM prd.ProductCategory WHERE CategoryCode=@CategoryCode;
  SELECT TOP(1) @UnitId=UnitId FROM #Source WHERE ProductKey=@ProductKey ORDER BY SourceNo;
  IF (SELECT COUNT(*) FROM prd.Product WHERE LTRIM(RTRIM(ProductName))=@ProductName AND ISNULL(ProductBrandId,0)=ISNULL(@BrandId,0))>1
   THROW 51661,N'Product name + brand is ambiguous.',1;
  SELECT @ProductId=Id FROM prd.Product WITH(UPDLOCK,HOLDLOCK) WHERE LTRIM(RTRIM(ProductName))=@ProductName AND ISNULL(ProductBrandId,0)=ISNULL(@BrandId,0);
  IF @ProductId IS NULL
  BEGIN
   SELECT @NextNo=ISNULL(MAX(TRY_CONVERT(int,SUBSTRING(ProductCode,LEN(@CategoryCode)+2,50))),0)+1
    FROM prd.Product WITH(UPDLOCK,HOLDLOCK) WHERE LEFT(ProductCode,LEN(@CategoryCode)+1)=@CategoryCode+N'-';
   SET @ProductCode=@CategoryCode+N'-'+CASE WHEN @NextNo<100000 THEN RIGHT(N'00000'+CONVERT(nvarchar(12),@NextNo),5) ELSE CONVERT(nvarchar(12),@NextNo) END;
   INSERT prd.Product(ProductCode,ProductName,ProductTypeId,ProductCategoryId,ProductBrandId,BaseUnitId,IsActive,CreatedAt,CreatedBy)
    VALUES(@ProductCode,@ProductName,@TypeId,@CategoryId,@BrandId,@UnitId,1,@Now,@Actor);
   SET @ProductId=CONVERT(int,SCOPE_IDENTITY());
  END
  ELSE IF EXISTS(SELECT 1 FROM prd.Product WHERE Id=@ProductId AND (ProductTypeId<>@TypeId OR ProductCategoryId<>@CategoryId OR IsActive=0))
   THROW 51661,N'Existing Product conflicts with source type/category/status.',1;
  IF EXISTS(SELECT 1 FROM prd.ProductInternalProfile WHERE ProductId=@ProductId AND (IsStockItem=0 OR IsSerialManaged=1 OR IsBatchManaged=1))
   THROW 51661,N'Existing Product inventory profile is incompatible.',1;
  IF NOT EXISTS(SELECT 1 FROM prd.ProductInternalProfile WHERE ProductId=@ProductId)
   INSERT prd.ProductInternalProfile(ProductId,IsPurchasable,IsStockItem,IsAssetItem,IsSerialManaged,IsBatchManaged,CreatedAt) VALUES(@ProductId,1,1,0,0,0,@Now);
  UPDATE #Source SET ProductId=@ProductId WHERE ProductKey=@ProductKey;
  FETCH NEXT FROM products INTO @ProductKey,@ProductName,@BrandName,@CategoryCode;
 END;
 CLOSE products;DEALLOCATE products;
 -- Match exact typed SKU attributes (including absence), base unit and NULL manufacturer part number.
 DECLARE @SkuKey int,@SkuId int,@SkuCode nvarchar(80),@SkuName nvarchar(200),@IsDefault bit;
 DECLARE skus CURSOR LOCAL FAST_FORWARD FOR SELECT DISTINCT SkuKey,ProductId,UnitId FROM #Source WHERE SkuKey IS NOT NULL ORDER BY SkuKey;
 OPEN skus;FETCH NEXT FROM skus INTO @SkuKey,@ProductId,@UnitId;
 WHILE @@FETCH_STATUS=0
 BEGIN
  SELECT sk.Id INTO #Match FROM prd.ProductSku sk WITH(UPDLOCK,HOLDLOCK)
  WHERE sk.ProductId=@ProductId AND sk.BaseUnitId=@UnitId AND sk.ManufacturerPartNumber IS NULL
   AND NOT EXISTS(SELECT a.Id,v.ValueText,v.ValueNumber FROM #Value v JOIN prd.ProductAttribute a ON a.AttributeCode=v.AttributeCode WHERE v.SkuKey=@SkuKey
    EXCEPT SELECT av.ProductAttributeId,av.ValueText,av.ValueNumber FROM prd.ProductAttributeValue av WHERE av.ProductId=@ProductId AND av.ProductSkuId=sk.Id)
   AND NOT EXISTS(SELECT av.ProductAttributeId,av.ValueText,av.ValueNumber FROM prd.ProductAttributeValue av WHERE av.ProductId=@ProductId AND av.ProductSkuId=sk.Id
    EXCEPT SELECT a.Id,v.ValueText,v.ValueNumber FROM #Value v JOIN prd.ProductAttribute a ON a.AttributeCode=v.AttributeCode WHERE v.SkuKey=@SkuKey)
   AND NOT EXISTS(SELECT 1 FROM prd.ProductAttributeValue av WHERE av.ProductSkuId=sk.Id AND (av.ValueBoolean IS NOT NULL OR av.ValueDate IS NOT NULL));
  IF (SELECT COUNT(*) FROM #Match)>1 THROW 51661,N'Duplicate existing natural SKU identity.',1;
  SET @SkuId=NULL;SELECT @SkuId=Id FROM #Match;DROP TABLE #Match;
  IF @SkuId IS NOT NULL AND EXISTS(SELECT 1 FROM prd.ProductSku WHERE Id=@SkuId AND IsActive=0)
   THROW 51661,N'Matching SKU is inactive.',1;
  IF @SkuId IS NULL
  BEGIN
   SELECT @ProductCode=ProductCode,@ProductName=ProductName FROM prd.Product WHERE Id=@ProductId;
   SET @IsDefault=CASE WHEN EXISTS(SELECT 1 FROM prd.ProductSku WHERE ProductId=@ProductId AND IsDefault=1) THEN 0 ELSE 1 END;
   IF @IsDefault=1 AND NOT EXISTS(SELECT 1 FROM prd.ProductSku WHERE SkuCode=@ProductCode) SET @SkuCode=@ProductCode;
   ELSE
   BEGIN
    SELECT @NextNo=ISNULL(MAX(TRY_CONVERT(int,SUBSTRING(SkuCode,LEN(@ProductCode)+2,80))),0)+1 FROM prd.ProductSku WITH(UPDLOCK,HOLDLOCK) WHERE LEFT(SkuCode,LEN(@ProductCode)+1)=@ProductCode+N'-';
    SET @SkuCode=@ProductCode+N'-'+CASE WHEN @NextNo<100000 THEN RIGHT(N'00000'+CONVERT(nvarchar(12),@NextNo),5) ELSE CONVERT(nvarchar(12),@NextNo) END;
   END;
   -- Display only: preserve the source's established readable specification; identity uses #Value, never SkuName.
   SELECT TOP(1) @SkuName=ProductName FROM #Source WHERE SkuKey=@SkuKey ORDER BY SourceNo;
   DECLARE @Display nvarchar(max);
   SELECT @Display=STRING_AGG(CONVERT(nvarchar(max),a.AttributeName+N'='+COALESCE(v.ValueText,FORMAT(v.ValueNumber,N'0.######',N'en-US'))+CASE WHEN u.Id IS NULL THEN N'' ELSE N' '+COALESCE(u.DisplaySymbol,u.UnitName) END),N' / ') WITHIN GROUP(ORDER BY a.SortOrder,a.AttributeCode)
    FROM #Value v JOIN prd.ProductAttribute a ON a.AttributeCode=v.AttributeCode LEFT JOIN cmn.Unit u ON u.Id=a.UnitId WHERE v.SkuKey=@SkuKey;
   SET @Display=@ProductName+CASE WHEN @Display IS NULL THEN N'' ELSE N' / '+@Display END;
   IF LEN(@Display)>200 THROW 51661,N'Generated SkuName exceeds schema length; no silent truncation.',1;
   SET @SkuName=@Display;
   INSERT prd.ProductSku(ProductId,SkuCode,SkuName,BaseUnitId,PurchaseUnitId,SalesUnitId,IsDefault,IsActive,CreatedAt)
    VALUES(@ProductId,@SkuCode,@SkuName,@UnitId,NULL,NULL,@IsDefault,1,@Now);
   SET @SkuId=CONVERT(int,SCOPE_IDENTITY());
   INSERT prd.ProductAttributeValue(ProductId,ProductSkuId,ProductAttributeId,ValueText,ValueNumber)
    SELECT @ProductId,@SkuId,a.Id,v.ValueText,v.ValueNumber FROM #Value v JOIN prd.ProductAttribute a ON a.AttributeCode=v.AttributeCode WHERE v.SkuKey=@SkuKey;
  END;
  UPDATE #Source SET ProductSkuId=@SkuId WHERE SkuKey=@SkuKey;
  FETCH NEXT FROM skus INTO @SkuKey,@ProductId,@UnitId;
 END;
 CLOSE skus;DEALLOCATE skus;
 -- Engineering aliases from Excel, one Product may have many; no source-tuple alias writes.
 INSERT prd.ProductAlias(ProductId,AliasName,AliasType,IsActive,CreatedAt)
 SELECT DISTINCT s.ProductId,LTRIM(RTRIM(a.AliasName)),N'Engineering',1,@Now FROM #Alias a JOIN #Source s ON s.ProductKey=a.ProductKey
 WHERE NOT EXISTS(SELECT 1 FROM prd.ProductAlias x WHERE x.ProductId=s.ProductId AND x.AliasName=LTRIM(RTRIM(a.AliasName)) COLLATE Latin1_General_100_CI_AS_SC);
 IF EXISTS(SELECT 1 FROM #Alias a JOIN #Source s ON s.ProductKey=a.ProductKey JOIN prd.ProductAlias x ON x.ProductId=s.ProductId AND x.AliasName=a.AliasName COLLATE Latin1_General_100_CI_AS_SC WHERE x.IsActive=0 OR x.AliasType<>N'Engineering')
  THROW 51661,N'Source alias exists with inactive status or different type; no silent change.',1;
 -- Initialize only used, genuinely Unassigned bins; log the assignment, preserve all historical movements.
 CREATE TABLE #Assigned(BinId int PRIMARY KEY,FromId int NULL,ToId int NOT NULL);
 UPDATE b SET CurrentWarehouseLocationId=s.LocationId,Status=N'Active',UpdatedAt=@Now,UpdatedBy=@Actor
 OUTPUT inserted.Id,deleted.CurrentWarehouseLocationId,inserted.CurrentWarehouseLocationId INTO #Assigned
 FROM inv.WarehouseBin b JOIN (SELECT DISTINCT BinId,LocationId FROM #Source WHERE BinId IS NOT NULL) s ON s.BinId=b.Id
 WHERE b.Status=N'Unassigned' AND b.CurrentWarehouseLocationId IS NULL;
 INSERT inv.WarehouseBinMovement(BinId,FromWarehouseLocationId,ToWarehouseLocationId,MovedAt,MovedBy,Reason,Remark,OperationId,CreatedAt,CreatedBy)
 SELECT BinId,FromId,ToId,@Now,@Actor,N'660 04版盤點：首次指派箱子所在 Level',N'僅初始化未指派箱子；不是庫存移轉。',N'660-DY-04-INIT-'+CONVERT(nvarchar(12),BinId),@Now,@Actor FROM #Assigned;
 IF EXISTS(SELECT 1 FROM #Source s JOIN inv.WarehouseBin b ON b.Id=s.BinId WHERE b.Status<>N'Active' OR b.CurrentWarehouseLocationId<>s.LocationId OR b.CurrentWarehouseLocationId IS NULL)
  THROW 51661,N'Bin current location validation failed.',1;
 INSERT inv.OpeningBalanceBatch(WarehouseId,BatchCode,BatchName,BatchType,Status,OpeningDate,Remarks,CreatedAt,CreatedBy)
 VALUES(@WarehouseId,@BatchCode,N'大園倉庫 04 版期初盤點（201筆，待人工審核）',N'INITIAL',N'Draft',@OpeningDate,
 N'來源：04_大園倉庫資材_期初開帳盤點_18筆回寫與現場確認.xlsx。SQL僅建立Draft；12筆現場確認，5筆暫無SKU。開帳日期為初始化參數，Posting前須人工確認。',@Now,@Actor);
 SET @BatchId=CONVERT(int,SCOPE_IDENTITY());
 INSERT inv.OpeningBalanceItem(OpeningBalanceBatchId,WarehouseId,ProductSkuId,WarehouseLocationId,BinId,InventoryLotId,SourceDescription,Status,ValidationStatus,ValidationMessage,
  AvailableQuantity,PendingInspectionQuantity,DamagedQuantity,ScrapQuantity,UnitCost,CreatedAt,CreatedBy)
 SELECT @BatchId,@WarehouseId,s.ProductSkuId,s.LocationId,s.BinId,NULL,s.SourceDescription,
  CASE WHEN s.ReviewReason IS NOT NULL THEN N'PendingReview' ELSE N'Draft' END,
  CASE WHEN s.ProductSkuId IS NULL THEN N'Blocking' ELSE N'Warning' END,
  CASE WHEN s.ProductSkuId IS NULL THEN N'現場尺寸未確認，未建立假規格SKU；確認後須指定正式SKU：'+COALESCE(s.ReviewReason,N'')
   WHEN s.ReviewReason IS NOT NULL THEN N'待現場確認：'+s.ReviewReason ELSE N'成本未知，仍可期初開帳；尚待人工審核。' END,
  s.Qty,0,0,0,NULL,@Now,@Actor FROM #Source s;
 -- Postconditions before COMMIT: every source line traces to exactly one persisted draft.
 IF (SELECT COUNT(*) FROM inv.OpeningBalanceItem WHERE OpeningBalanceBatchId=@BatchId)<>201
  OR EXISTS(SELECT 1 FROM #Source s WHERE (SELECT COUNT(*) FROM inv.OpeningBalanceItem i WHERE i.OpeningBalanceBatchId=@BatchId AND i.SourceDescription=s.SourceDescription AND i.AvailableQuantity=s.Qty AND ISNULL(i.ProductSkuId,0)=ISNULL(s.ProductSkuId,0) AND i.WarehouseLocationId=s.LocationId AND ISNULL(i.BinId,0)=ISNULL(s.BinId,0) AND i.InventoryLotId IS NULL)<>1)
  THROW 51661,N'Persisted Draft/source reconciliation failed.',1;
 IF EXISTS(SELECT 1 FROM inv.InventoryTransaction WHERE OpeningBalanceBatchId=@BatchId)
  THROW 51661,N'Unexpected ledger posting; transaction rolled back.',1;
 IF EXISTS(SELECT 1 FROM #Source s JOIN prd.ProductSku sk ON sk.Id=s.ProductSkuId WHERE sk.ProductId<>s.ProductId OR sk.BaseUnitId<>s.UnitId)
  THROW 51661,N'SKU Product/unit mismatch.',1;
 COMMIT;
 SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
 SELECT @BatchId AS OpeningBalanceBatchId,@BatchCode AS BatchCode,N'Draft only; review in /Inventory/OpeningBalances before Posting.' AS Result;
 SELECT UnitCode,COUNT(*) AS SourceRows,SUM(Qty) AS SourceQuantity FROM #Source GROUP BY UnitCode ORDER BY UnitCode;
 SELECT SourceNo,ExcelRow,ProductId,ProductSkuId,LocationCode,BinCode,UnitCode,Qty,ReviewReason FROM #Source ORDER BY SourceNo;
END TRY
BEGIN CATCH
 IF CURSOR_STATUS('local','products')>=0 CLOSE products;
 IF CURSOR_STATUS('local','products')>=-1 DEALLOCATE products;
 IF CURSOR_STATUS('local','skus')>=0 CLOSE skus;
 IF CURSOR_STATUS('local','skus')>=-1 DEALLOCATE skus;
 IF @@TRANCOUNT>0 ROLLBACK;
 SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
 THROW;
END CATCH;
