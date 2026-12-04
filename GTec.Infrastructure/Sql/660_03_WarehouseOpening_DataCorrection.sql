/* 660 R07 | TestProcurixDb only | DATA CORRECTION, NOT A POSTING SCRIPT.
   Truth: 06 Excel (3) + user decisions 2026-10-29.
   Metric lengths: cm -> mm, m -> mm; nominal pipe inch attributes and quantity units unchanged.
   Existing 201 items are asserted, never recreated. No batch/ledger/lot/balance inserts.
   Run alone, BEFORE Check -> Prepare -> Post in /Inventory/OpeningBalances.
   Post/Reverse/ReadyToPost or any formal source ledger causes THROW.
   Rerun after a successful correction verifies the result and skips writes.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET ARITHABORT ON;
SET NUMERIC_ROUNDABORT OFF;
IF DB_NAME()<>N'TestProcurixDb' THROW 51663,N'660_03 requires TestProcurixDb.',1;
IF @@TRANCOUNT<>0 THROW 51663,N'Run without an ambient transaction.',1;
DECLARE @BatchCode nvarchar(80)=N'OB-DY-660-20261027',@BatchId int,@WarehouseId int;
DECLARE @Now datetime2(7)=SYSUTCDATETIME(),@Actor nvarchar(450)=N'660-R07-DataCorrection';
DECLARE @Done bit=0,@OldJson nvarchar(max),@NewJson nvarchar(max);
DROP TABLE IF EXISTS #Manifest,#Plan,#PlanSource,#Desired,#OldAttribute,#Match,#Resolved;
CREATE TABLE #Manifest(SourceNo int PRIMARY KEY,ItemId int UNIQUE,LocationCode nvarchar(150) COLLATE DATABASE_DEFAULT,
 BinCode nvarchar(80) COLLATE DATABASE_DEFAULT NULL,Qty decimal(18,4),SourceDescription nvarchar(1000) COLLATE DATABASE_DEFAULT,OldSkuId int NULL);
CREATE TABLE #Plan(PlanId int PRIMARY KEY,OldSkuId int NULL,ProductId int,BaseUnitId int);
CREATE TABLE #PlanSource(PlanId int,SourceNo int PRIMARY KEY);
CREATE TABLE #Desired(PlanId int,AttributeCode nvarchar(50) COLLATE DATABASE_DEFAULT,ValueText nvarchar(1000) COLLATE DATABASE_DEFAULT NULL,ValueNumber decimal(18,6) NULL,PRIMARY KEY(PlanId,AttributeCode));
CREATE TABLE #OldAttribute(PlanId int,AttributeCode nvarchar(50) COLLATE DATABASE_DEFAULT,ValueText nvarchar(1000) COLLATE DATABASE_DEFAULT NULL,ValueNumber decimal(18,6) NULL,PRIMARY KEY(PlanId,AttributeCode));
CREATE TABLE #Match(Id int PRIMARY KEY);
CREATE TABLE #Resolved(PlanId int PRIMARY KEY,SkuId int);
INSERT #Manifest(SourceNo,ItemId,LocationCode,BinCode,Qty,SourceDescription,OldSkuId) VALUES
(1,1,N'WH-DY-A-R01-L02',N'BIN-0003',35,N'660-DY-04|Row=001|ExcelRow=7|原稿=A-R01.pdf P02|工程用語=ENT 6分管接|原規格=3/4吋|備註=',1),
(2,2,N'WH-DY-A-R01-L02',N'BIN-0004',76,N'660-DY-04|Row=002|ExcelRow=8|原稿=A-R01.pdf P03|工程用語=ENT 4分管接|原規格=1/2吋|備註=',2),
(3,3,N'WH-DY-A-R01-L02',N'BIN-0005',108,N'660-DY-04|Row=003|ExcelRow=9|原稿=A-R01.pdf P04|工程用語=ENT 1吋管接|原規格=1吋|備註=',3),
(4,4,N'WH-DY-A-R01-L02',N'BIN-0006',59,N'660-DY-04|Row=004|ExcelRow=10|原稿=A-R01.pdf P05|工程用語=ENT 1.5吋管接|原規格=1.5吋|備註=',4),
(5,5,N'WH-DY-A-R01-L03',N'BIN-0007',9,N'660-DY-04|Row=005|ExcelRow=11|原稿=A-R01.pdf P06|工程用語=ENT 90°彎頭|原規格=1吋|備註=',5),
(6,6,N'WH-DY-A-R01-L03',N'BIN-0008',31,N'660-DY-04|Row=006|ExcelRow=12|原稿=A-R01.pdf P07|工程用語=ENT 90°彎頭|原規格=3/4吋|備註=',6),
(7,7,N'WH-DY-A-R01-L03',N'BIN-0008',10,N'660-DY-04|Row=007|ExcelRow=13|原稿=A-R01.pdf P08|工程用語=ENT 45°彎頭|原規格=1吋|備註=',7),
(8,8,N'WH-DY-A-R01-L03',N'BIN-0009',14,N'660-DY-04|Row=008|ExcelRow=14|原稿=A-R01.pdf P09|工程用語=ENT 90°彎頭|原規格=1吋|備註=',5),
(9,9,N'WH-DY-A-R01-L03',N'BIN-0010',20,N'660-DY-04|Row=009|ExcelRow=15|原稿=A-R01.pdf P10|工程用語=白鐵 6分 90°彎頭|原規格=3/4吋|備註=',8),
(10,10,N'WH-DY-A-R01-L04',N'BIN-0011',40,N'660-DY-04|Row=010|ExcelRow=16|原稿=A-R01.pdf P11|工程用語=ENT 45°彎頭|原規格=1.5吋|備註=',9),
(11,11,N'WH-DY-A-R01-L04',N'BIN-0012',40,N'660-DY-04|Row=011|ExcelRow=17|原稿=A-R01.pdf P12|工程用語=ENT 90°彎頭|原規格=1.5吋|備註=',10),
(12,12,N'WH-DY-A-R01-L04',N'BIN-0013',150,N'660-DY-04|Row=012|ExcelRow=18|原稿=A-R01.pdf P13|工程用語=ENT 45°彎頭|原規格=3/4吋|備註=',11),
(13,13,N'WH-DY-A-R01-L04',N'BIN-0014',112,N'660-DY-04|Row=013|ExcelRow=19|原稿=A-R01.pdf P14|工程用語=ENT 45°彎頭|原規格=3/4吋|備註=',11),
(14,14,N'WH-DY-A-R01-L05',N'BIN-0015',30,N'660-DY-04|Row=014|ExcelRow=20|原稿=A-R01.pdf P15|工程用語=ENT 90°彎頭|原規格=1.5吋|備註=',10),
(15,15,N'WH-DY-A-R01-L05',N'BIN-0016',30,N'660-DY-04|Row=015|ExcelRow=21|原稿=A-R01.pdf P16|工程用語=ENT 90°彎頭|原規格=1.5吋|備註=',10),
(16,16,N'WH-DY-A-R01-L05',N'BIN-0017',40,N'660-DY-04|Row=016|ExcelRow=22|原稿=A-R01.pdf P17|工程用語=ENT 90°彎頭|原規格=1.5吋|備註=',10),
(17,17,N'WH-DY-A-R01-L05',N'BIN-0018',40,N'660-DY-04|Row=017|ExcelRow=23|原稿=A-R01.pdf P18|工程用語=ENT 45°彎頭|原規格=1.5吋|備註=',9),
(18,18,N'WH-DY-A-R01-L05',N'BIN-0019',30,N'660-DY-04|Row=018|ExcelRow=24|原稿=A-R01.pdf P19|工程用語=ENT 90°彎頭|原規格=1.5吋|備註=',10),
(19,19,N'WH-DY-A-R01-L05',N'BIN-0020',30,N'660-DY-04|Row=019|ExcelRow=25|原稿=A-R01.pdf P20|工程用語=ENT 90°彎頭|原規格=1.5吋|備註=',10),
(20,20,N'WH-DY-A-R01-L05',N'BIN-0021',20,N'660-DY-04|Row=020|ExcelRow=26|原稿=A-R01.pdf P21|工程用語=ENT 90°彎頭|原規格=1.5吋|備註=',10),
(21,21,N'WH-DY-A-R01-L05',N'BIN-0022',20,N'660-DY-04|Row=021|ExcelRow=27|原稿=A-R01.pdf P22|工程用語=ENT 45°彎頭|原規格=1.5吋|備註=',9),
(22,22,N'WH-DY-A-R02-L02',N'BIN-0023',29,N'660-DY-04|Row=022|ExcelRow=28|原稿=A-R02 P01|工程用語=ENT 45°彎頭|原規格=1吋|備註=',7),
(23,23,N'WH-DY-A-R02-L02',N'BIN-0024',38,N'660-DY-04|Row=023|ExcelRow=29|原稿=A-R02 P02|工程用語=葫蘆吊|原規格=4吋|備註=',12),
(24,24,N'WH-DY-A-R02-L02',N'BIN-0025',28,N'660-DY-04|Row=024|ExcelRow=30|原稿=A-R02 P03|工程用語=ENT 90°彎頭|原規格=1吋|備註=',5),
(25,25,N'WH-DY-A-R02-L03',N'BIN-0026',52,N'660-DY-04|Row=025|ExcelRow=31|原稿=A-R02 P04|工程用語=RSG 管保護蓋|原規格=1-1/4吋|備註=原稿規格為1.2吋，已正規化為1-1/4吋。',13),
(26,26,N'WH-DY-A-R02-L03',N'BIN-0026',16,N'660-DY-04|Row=026|ExcelRow=32|原稿=A-R02 P05|工程用語=外牙護口|原規格=1-1/4吋|備註=原稿規格為1.2吋，已正規化為1-1/4吋；正式品名暫保留「外牙護口」，請現場確認。|現場待確認=正式品名「外牙護口」是否需改為更正式名稱',14),
(27,27,N'WH-DY-A-R02-L04',N'BIN-0027',54,N'660-DY-04|Row=027|ExcelRow=33|原稿=A-R02 P06|工程用語=ENT 管接|原規格=2.5吋|備註=',15),
(28,28,N'WH-DY-A-R02-L04',N'BIN-0028',233,N'660-DY-04|Row=028|ExcelRow=34|原稿=A-R02 P07|工程用語=ENT 管接|原規格=1吋|備註=',3),
(29,29,N'WH-DY-A-R02-L04',N'BIN-0029',332,N'660-DY-04|Row=029|ExcelRow=35|原稿=A-R02 P08|工程用語=葫蘆吊|原規格=3/4吋|備註=',16),
(30,30,N'WH-DY-A-R02-L05',N'BIN-0030',10,N'660-DY-04|Row=030|ExcelRow=36|原稿=A-R02 P09|工程用語=ENT 管接|原規格=5吋|備註=',17),
(31,31,N'WH-DY-A-R02-L05',N'BIN-0030',13,N'660-DY-04|Row=031|ExcelRow=37|原稿=A-R02 P09|工程用語=ENT 管接|原規格=4吋|備註=',18),
(32,32,N'WH-DY-A-R02-L05',N'BIN-0031',55,N'660-DY-04|Row=032|ExcelRow=38|原稿=A-R02 P10|工程用語=ENT 管接|原規格=3吋|備註=',19),
(33,33,N'WH-DY-A-R03-L01',N'BIN-0032',250,N'660-DY-04|Row=033|ExcelRow=39|原稿=A-R03 P01|工程用語=葫蘆吊|原規格=1.5吋|備註=',20),
(34,34,N'WH-DY-A-R03-L01',N'BIN-0033',28,N'660-DY-04|Row=034|ExcelRow=40|原稿=A-R03 P02|工程用語=ENT 螺絲式盒接|原規格=2吋|備註=',21),
(35,35,N'WH-DY-A-R03-L01',N'BIN-0034',10,N'660-DY-04|Row=035|ExcelRow=41|原稿=A-R03 P03|工程用語=立布 (Nipple)|原規格=4吋|備註=',22),
(36,36,N'WH-DY-A-R03-L01',N'BIN-0034',3,N'660-DY-04|Row=036|ExcelRow=42|原稿=A-R03 P03|工程用語=立布 (Nipple)|原規格=5吋|備註=',23),
(37,37,N'WH-DY-A-R03-L02',N'BIN-0035',180,N'660-DY-04|Row=037|ExcelRow=43|原稿=A-R03 P04|工程用語=葫蘆吊|原規格=1吋|備註=',24),
(38,38,N'WH-DY-A-R03-L02',N'BIN-0036',134,N'660-DY-04|Row=038|ExcelRow=44|原稿=A-R03 P05|工程用語=ENT 管接|原規格=1吋|備註=',3),
(39,39,N'WH-DY-A-R03-L02',N'BIN-0037',175,N'660-DY-04|Row=039|ExcelRow=45|原稿=A-R03 P06|工程用語=ENT 管接|原規格=3/4吋|備註=',1),
(40,40,N'WH-DY-A-R03-L02',N'BIN-0037',112,N'660-DY-04|Row=040|ExcelRow=46|原稿=A-R03 P06|工程用語=ENT 管接|原規格=1吋|備註=',3),
(41,41,N'WH-DY-A-R03-L02',N'BIN-0038',108,N'660-DY-04|Row=041|ExcelRow=47|原稿=A-R03 P07|工程用語=葫蘆吊|原規格=3/4吋|備註=',16),
(42,42,N'WH-DY-A-R03-L02',N'BIN-0038',28,N'660-DY-04|Row=042|ExcelRow=48|原稿=A-R03 P07|工程用語=葫蘆吊|原規格=2吋|備註=',25),
(43,43,N'WH-DY-A-R03-L03',N'BIN-0039',98,N'660-DY-04|Row=043|ExcelRow=49|原稿=A-R03 P08|工程用語=塞頭|原規格=1吋|備註=',26),
(44,44,N'WH-DY-A-R03-L03',N'BIN-0040',2,N'660-DY-04|Row=044|ExcelRow=50|原稿=A-R03 P09|工程用語=RSG 90°彎頭|原規格=1-1/4吋|備註=原稿規格為1.2吋，已正規化為1-1/4吋；品名「RSG 90°彎頭」請現場確認。|現場待確認=品名「RSG 90°彎頭」是否為正式名稱',27),
(45,45,N'WH-DY-A-R03-L03',N'BIN-0041',57,N'660-DY-04|Row=045|ExcelRow=51|原稿=A-R03 P10|工程用語=RSG 90°彎頭|原規格=1吋|備註=',28),
(46,46,N'WH-DY-A-R03-L03',N'BIN-0042',47,N'660-DY-04|Row=046|ExcelRow=52|原稿=A-R03 P11|工程用語=RSG 45°彎頭|原規格=1吋|備註=',29),
(47,47,N'WH-DY-A-R03-L04',N'BIN-0043',100,N'660-DY-04|Row=047|ExcelRow=53|原稿=A-R03 P12|工程用語=萬向吊架上部|原規格=4.5cm|備註=原稿記錄 4.5cm，推測標準規格可能為 42mm，待實物確認',30),
(48,48,N'WH-DY-A-R03-L04',N'BIN-0044',130,N'660-DY-04|Row=048|ExcelRow=54|原稿=A-R03 P13|工程用語=萬向吊架上部|原規格=4.5cm|備註=原稿記錄 4.5cm，推測標準規格可能為 42mm，待實物確認',30),
(49,49,N'WH-DY-A-R03-L04',N'BIN-0045',57,N'660-DY-04|Row=049|ExcelRow=55|原稿=A-R03 P14|工程用語=萬向吊架上部|原規格=2.5cm|備註=原稿記錄 2.5cm，推測標準規格可能為 25mm，待實物確認',31),
(50,50,N'WH-DY-A-R03-L04',N'BIN-0045',30,N'660-DY-04|Row=050|ExcelRow=56|原稿=A-R03 P15|工程用語=萬向吊架下部|原規格=|備註=目前確認「萬向吊架下部」沒有規格；仍請工程師確認是否確實無其他型式／尺寸差異。|現場待確認=萬向吊架下部是否確實沒有其他型式／尺寸規格',32),
(51,51,N'WH-DY-A-R03-L04',N'BIN-0046',16,N'660-DY-04|Row=051|ExcelRow=57|原稿=A-R03 P16|工程用語=防爆盒 三通|原規格=1吋|備註=原稿工程用語為防爆盒；此筆為三通型式',33),
(52,52,N'WH-DY-A-R03-L04',N'BIN-0046',3,N'660-DY-04|Row=052|ExcelRow=58|原稿=A-R03 P16|工程用語=防爆盒 四通|原規格=1吋|備註=原稿工程用語為防爆盒；此筆為四通型式',34),
(53,53,N'WH-DY-A-R03-L04',N'BIN-0046',8,N'660-DY-04|Row=053|ExcelRow=59|原稿=A-R03 P16|工程用語=LB 型防爆穿線盒|原規格=1吋|備註=',35),
(54,54,N'WH-DY-A-R03-L04',N'BIN-0046',2,N'660-DY-04|Row=054|ExcelRow=60|原稿=A-R03 P16|工程用語=LB 型防爆穿線盒|原規格=3/4吋|備註=',36),
(55,55,N'WH-DY-A-R03-L05',N'BIN-0047',45,N'660-DY-04|Row=055|ExcelRow=61|原稿=A-R03 P17|工程用語=防爆盒 雙開|原規格=1吋|備註=原稿工程用語為防爆盒；此筆為雙開型式',37),
(56,56,N'WH-DY-A-R03-L05',N'BIN-0048',190,N'660-DY-04|Row=056|ExcelRow=62|原稿=A-R03 P18|工程用語=RSG 小S|原規格=1吋|備註=S 型 RSG 彎管，用於小幅度偏移／繞障礙',38),
(57,57,N'WH-DY-A-R03-L05',N'BIN-0049',4,N'660-DY-04|Row=057|ExcelRow=63|原稿=A-R03 P19|工程用語=ENT 盒接|原規格=5吋|備註=',39),
(58,58,N'WH-DY-A-R03-L05',N'BIN-0049',12,N'660-DY-04|Row=058|ExcelRow=64|原稿=A-R03 P19|工程用語=ENT 盒接|原規格=3吋|備註=',40),
(59,59,N'WH-DY-A-R03-L05',NULL,1,N'660-DY-04|Row=059|ExcelRow=65|原稿=A-R03 P19|工程用語=PVC 橘管 45°彎頭|原規格=10吋|備註=',41),
(60,60,N'WH-DY-A-R03-L05',NULL,1,N'660-DY-04|Row=060|ExcelRow=66|原稿=A-R03 P19|工程用語=PVC 橘管 45°彎頭|原規格=12吋|備註=',42),
(61,61,N'WH-DY-A-R04-L01',N'BIN-0050',85,N'660-DY-04|Row=061|ExcelRow=67|原稿=A-R04 P01|工程用語=PVC 末端塞頭|原規格=2吋|備註=顏色未確認，不確定是否為橘色',43),
(62,62,N'WH-DY-A-R04-L01',N'BIN-0051',238,N'660-DY-04|Row=062|ExcelRow=68|原稿=A-R04 P02|工程用語=PVC 管接|原規格=1-1/4吋|備註=原稿規格為1.2吋，已正規化為1-1/4吋；顏色不推定橘色，顏色應作為SKU Attribute，請現場確認實際顏色。|現場待確認=確認實際顏色；顏色需作為SKU Attribute',44),
(63,63,N'WH-DY-A-R04-L01',N'BIN-0052',129,N'660-DY-04|Row=063|ExcelRow=69|原稿=A-R04 P03|工程用語=PVC 45°彎頭|原規格=1.5吋|備註=顏色未確認，不確定是否為橘色',45),
(64,64,N'WH-DY-A-R04-L02',N'BIN-0053',238,N'660-DY-04|Row=064|ExcelRow=70|原稿=A-R04 P04|工程用語=PVC 模板塑膠彎頭|原規格=3/4吋|備註=原稿規格為6分；顏色未確認，不確定是否為橘色',46),
(65,65,N'WH-DY-A-R04-L02',NULL,2,N'660-DY-04|Row=065|ExcelRow=71|原稿=A-R04 P05|工程用語=橘色清潔蓋|原規格=8吋|備註=',47),
(66,66,N'WH-DY-A-R04-L02',NULL,2,N'660-DY-04|Row=066|ExcelRow=72|原稿=A-R04 P06|工程用語=90°彎頭|原規格=6吋|備註=',48),
(67,67,N'WH-DY-A-R04-L02',NULL,7,N'660-DY-04|Row=067|ExcelRow=73|原稿=A-R04 P06|工程用語=90°彎頭|原規格=8吋|備註=',49),
(68,68,N'WH-DY-A-R04-L03',NULL,4,N'660-DY-04|Row=068|ExcelRow=74|原稿=A-R04 P07|工程用語=管接|原規格=6吋|備註=',50),
(69,69,N'WH-DY-A-R04-L03',NULL,1,N'660-DY-04|Row=069|ExcelRow=75|原稿=A-R04 P07|工程用語=管接|原規格=8吋|備註=',51),
(70,70,N'WH-DY-A-R04-L03',NULL,2,N'660-DY-04|Row=070|ExcelRow=76|原稿=A-R04 P07|工程用語=管接|原規格=10吋|備註=',52),
(71,71,N'WH-DY-A-R04-L03',NULL,7,N'660-DY-04|Row=071|ExcelRow=77|原稿=A-R04 P07|工程用語=管接|原規格=12吋|備註=',53),
(72,72,N'WH-DY-A-R04-L03',NULL,2,N'660-DY-04|Row=072|ExcelRow=78|原稿=A-R04 P08|工程用語=45°彎頭|原規格=5吋|備註=',54),
(73,73,N'WH-DY-A-R04-L03',NULL,1,N'660-DY-04|Row=073|ExcelRow=79|原稿=A-R04 P08|工程用語=45°彎頭|原規格=8吋|備註=',55),
(74,74,N'WH-DY-A-R04-L03',NULL,1,N'660-DY-04|Row=074|ExcelRow=80|原稿=A-R04 P08|工程用語=45°彎頭|原規格=2吋|備註=',56),
(75,75,N'WH-DY-A-R04-L03',NULL,1,N'660-DY-04|Row=075|ExcelRow=81|原稿=A-R04 P08|工程用語=45°彎頭|原規格=3吋|備註=',57),
(76,76,N'WH-DY-A-R04-L03',NULL,2,N'660-DY-04|Row=076|ExcelRow=82|原稿=A-R04 P09|工程用語=斜T|原規格=6吋×4吋|備註=',58),
(77,77,N'WH-DY-A-R04-L03',NULL,5,N'660-DY-04|Row=077|ExcelRow=83|原稿=A-R04 P09|工程用語=斜T|原規格=6吋×2吋|備註=',59),
(78,78,N'WH-DY-A-R04-L03',NULL,1,N'660-DY-04|Row=078|ExcelRow=84|原稿=A-R04 P10|工程用語=正T|原規格=6吋×4吋|備註=',60),
(79,79,N'WH-DY-A-R04-L04',NULL,5,N'660-DY-04|Row=079|ExcelRow=85|原稿=A-R04 P11|工程用語=斜T|原規格=6吋×6吋|備註=',61),
(80,80,N'WH-DY-A-R04-L04',NULL,4,N'660-DY-04|Row=080|ExcelRow=86|原稿=A-R04 P11|工程用語=斜T|原規格=8吋×4吋|備註=',62),
(81,81,N'WH-DY-A-R04-L04',NULL,8,N'660-DY-04|Row=081|ExcelRow=87|原稿=A-R04 P12|工程用語=45°清潔口|原規格=2吋|備註=',63),
(82,82,N'WH-DY-A-R04-L05',NULL,2,N'660-DY-04|Row=082|ExcelRow=88|原稿=A-R04 P13|工程用語=斜T|原規格=8吋×4吋|備註=',62),
(83,83,N'WH-DY-A-R04-L05',NULL,2,N'660-DY-04|Row=083|ExcelRow=89|原稿=A-R04 P13|工程用語=斜T|原規格=8吋×5吋|備註=',64),
(84,84,N'WH-DY-A-R04-L05',NULL,3,N'660-DY-04|Row=084|ExcelRow=90|原稿=A-R04 P13|工程用語=斜T|原規格=8吋×8吋|備註=',65),
(85,85,N'WH-DY-A-R04-L05',NULL,1,N'660-DY-04|Row=085|ExcelRow=91|原稿=A-R04 P13|工程用語=斜T|原規格=12吋×5吋|備註=',66),
(86,86,N'WH-DY-A-R05-L01',N'BIN-0054',26,N'660-DY-04|Row=086|ExcelRow=92|原稿=A-R05 P01|工程用語=PVC 90°彎頭|原規格=1吋|備註=顏色未確認；非橘色排水管件系列',67),
(87,87,N'WH-DY-A-R05-L01',N'BIN-0055',21,N'660-DY-04|Row=087|ExcelRow=93|原稿=A-R05 P02|工程用語=PVC 90°彎頭|原規格=1.5吋|備註=顏色未確認；非橘色排水管件系列',68),
(88,88,N'WH-DY-A-R05-L01',N'BIN-0056',29,N'660-DY-04|Row=088|ExcelRow=94|原稿=A-R05 P03|工程用語=PVC 90°彎頭|原規格=1.5吋|備註=顏色未確認；非橘色排水管件系列',68),
(89,89,N'WH-DY-A-R05-L02',N'BIN-0057',11,N'660-DY-04|Row=089|ExcelRow=95|原稿=A-R05 P04|工程用語=PVC 大小頭|原規格=2吋×1.5吋|備註=',69),
(90,90,N'WH-DY-A-R05-L02',N'BIN-0057',43,N'660-DY-04|Row=090|ExcelRow=96|原稿=A-R05 P04|工程用語=PVC 大小頭|原規格=2吋×1吋|備註=',70),
(91,91,N'WH-DY-A-R05-L02',N'BIN-0058',80,N'660-DY-04|Row=091|ExcelRow=97|原稿=A-R05 P05|工程用語=PVC 90°彎頭|原規格=1吋|備註=',67),
(92,92,N'WH-DY-A-R05-L02',N'BIN-0058',77,N'660-DY-04|Row=092|ExcelRow=98|原稿=A-R05 P06|工程用語=PVC 管接|原規格=3/4吋|備註=原稿規格為6分；與前頁 PVC 90°彎頭放置於同一 BIN',71),
(93,93,N'WH-DY-A-R05-L02',N'BIN-0059',255,N'660-DY-04|Row=093|ExcelRow=99|原稿=A-R05 P07|工程用語=PVC 三通|原規格=1吋×3/4吋×1吋|備註=規格尺寸順序：主管入口 × 支管 × 主管出口',72),
(94,94,N'WH-DY-A-R05-L02',N'BIN-0059',12,N'660-DY-04|Row=094|ExcelRow=100|原稿=A-R05 P07|工程用語=PVC 三通|原規格=2吋×1吋×1吋|備註=規格尺寸順序：主管入口 × 支管 × 主管出口',73),
(95,95,N'WH-DY-A-R05-L03',N'BIN-0060',13,N'660-DY-04|Row=095|ExcelRow=101|原稿=A-R05 P08|工程用語=鑄鐵45°彎頭|原規格=3吋|備註=',74),
(96,96,N'WH-DY-A-R05-L03',NULL,8,N'660-DY-04|Row=096|ExcelRow=102|原稿=A-R05 P09|工程用語=白鐵45°彎頭|原規格=2.5吋|備註=',75),
(97,97,N'WH-DY-A-R05-L03',NULL,6,N'660-DY-04|Row=097|ExcelRow=103|原稿=A-R05 P09|工程用語=白鐵45°彎頭|原規格=3吋|備註=',76),
(98,98,N'WH-DY-A-R05-L03',NULL,1,N'660-DY-04|Row=098|ExcelRow=104|原稿=A-R05 P09|工程用語=白鐵45°彎頭|原規格=1.5吋|備註=',77),
(99,99,N'WH-DY-A-R05-L03',NULL,1,N'660-DY-04|Row=099|ExcelRow=105|原稿=A-R05 P10|工程用語=白鐵45°彎頭|原規格=5吋|備註=',78),
(100,100,N'WH-DY-A-R05-L03',NULL,2,N'660-DY-04|Row=100|ExcelRow=106|原稿=A-R05 P11|工程用語=白鐵大小頭|原規格=4吋×3吋|備註=原稿品名：白鐵大小頭管接',79),
(101,101,N'WH-DY-A-R05-L03',NULL,5,N'660-DY-04|Row=101|ExcelRow=107|原稿=A-R05 P12|工程用語=白鐵三通|原規格=2.5吋|備註=',80),
(102,102,N'WH-DY-A-R05-L03',NULL,1,N'660-DY-04|Row=102|ExcelRow=108|原稿=A-R05 P12|工程用語=白鐵三通|原規格=3吋|備註=',81),
(103,103,N'WH-DY-A-R05-L03',NULL,3,N'660-DY-04|Row=103|ExcelRow=109|原稿=A-R05 P12|工程用語=白鐵三通|原規格=2.5吋×3/4吋|備註=',82),
(104,104,N'WH-DY-A-R05-L03',NULL,2,N'660-DY-04|Row=104|ExcelRow=110|原稿=A-R05 P12|工程用語=白鐵三通|原規格=3吋×3/4吋|備註=',83),
(105,105,N'WH-DY-A-R05-L03',NULL,3,N'660-DY-04|Row=105|ExcelRow=111|原稿=A-R05 P12|工程用語=白鐵三通|原規格=3吋×2吋|備註=',84),
(106,106,N'WH-DY-A-R05-L03',NULL,1,N'660-DY-04|Row=106|ExcelRow=112|原稿=A-R05 P12|工程用語=白鐵大小頭|原規格=2.5吋×1.5吋|備註=',85),
(107,107,N'WH-DY-A-R05-L03',NULL,1,N'660-DY-04|Row=107|ExcelRow=113|原稿=A-R05 P12|工程用語=白鐵大小頭|原規格=2吋×1吋|備註=',86),
(108,108,N'WH-DY-A-R05-L03',NULL,1,N'660-DY-04|Row=108|ExcelRow=114|原稿=A-R05 P12|工程用語=白鐵大小頭|原規格=1吋×1/2吋|備註=原稿規格為1吋×4分',87),
(109,109,N'WH-DY-A-R05-L04',N'BIN-0061',3,N'660-DY-04|Row=109|ExcelRow=115|原稿=A-R05 P13|工程用語=鑄鐵45°彎頭|原規格=2.5吋|備註=',88),
(110,110,N'WH-DY-A-R05-L04',N'BIN-0061',2,N'660-DY-04|Row=110|ExcelRow=116|原稿=A-R05 P13|工程用語=鑄鐵45°彎頭|原規格=3吋|備註=',74),
(111,111,N'WH-DY-A-R05-L04',N'BIN-0061',20,N'660-DY-04|Row=111|ExcelRow=117|原稿=A-R05 P13|工程用語=鑄鐵45°彎頭|原規格=2吋|備註=',89),
(112,112,N'WH-DY-A-R05-L04',NULL,12,N'660-DY-04|Row=112|ExcelRow=118|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=4吋×2吋|備註=',90),
(113,113,N'WH-DY-A-R05-L04',NULL,3,N'660-DY-04|Row=113|ExcelRow=119|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=4吋×2.5吋|備註=',91),
(114,114,N'WH-DY-A-R05-L04',NULL,1,N'660-DY-04|Row=114|ExcelRow=120|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=4吋×3吋|備註=',92),
(115,115,N'WH-DY-A-R05-L04',NULL,6,N'660-DY-04|Row=115|ExcelRow=121|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=3吋×2.5吋|備註=',93),
(116,116,N'WH-DY-A-R05-L04',NULL,2,N'660-DY-04|Row=116|ExcelRow=122|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=2.5吋×2吋|備註=',94),
(117,117,N'WH-DY-A-R05-L04',NULL,2,N'660-DY-04|Row=117|ExcelRow=123|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=3吋×2吋|備註=',95),
(118,118,N'WH-DY-A-R05-L04',NULL,2,N'660-DY-04|Row=118|ExcelRow=124|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=2.5吋×1吋|備註=',96),
(119,119,N'WH-DY-A-R05-L04',NULL,8,N'660-DY-04|Row=119|ExcelRow=125|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=2.5吋×1.5吋|備註=',97),
(120,120,N'WH-DY-A-R05-L04',NULL,2,N'660-DY-04|Row=120|ExcelRow=126|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=3吋×3/4吋|備註=原稿規格為3吋×6分',98),
(121,121,N'WH-DY-A-R05-L04',NULL,1,N'660-DY-04|Row=121|ExcelRow=127|原稿=A-R05 P14|工程用語=鑄鐵大小頭|原規格=3吋×1吋|備註=',99),
(122,122,N'WH-DY-A-R05-L04',NULL,5,N'660-DY-04|Row=122|ExcelRow=128|原稿=A-R05 P15|工程用語=鑄鐵三通|原規格=2.5吋|備註=',100),
(123,123,N'WH-DY-A-R05-L04',NULL,2,N'660-DY-04|Row=123|ExcelRow=129|原稿=A-R05 P15|工程用語=鑄鐵三通|原規格=3吋|備註=',101),
(124,124,N'WH-DY-A-R05-L04',NULL,13,N'660-DY-04|Row=124|ExcelRow=130|原稿=A-R05 P15|工程用語=鑄鐵三通|原規格=3吋×1.5吋|備註=原稿以接口數量記錄；正式規格以主管徑×支管徑表示。',102),
(125,125,N'WH-DY-A-R05-L04',NULL,2,N'660-DY-04|Row=125|ExcelRow=131|原稿=A-R05 P15|工程用語=鑄鐵三通|原規格=2吋×1吋|備註=原稿以接口數量記錄；正式規格以主管徑×支管徑表示。',103),
(126,126,N'WH-DY-A-R05-L04',NULL,5,N'660-DY-04|Row=126|ExcelRow=132|原稿=A-R05 P15|工程用語=鑄鐵三通|原規格=4吋×3/4吋|備註=原稿以接口數量記錄；正式規格以主管徑×支管徑表示。',104),
(127,127,N'WH-DY-A-R05-L04',NULL,5,N'660-DY-04|Row=127|ExcelRow=133|原稿=A-R05 P15|工程用語=鑄鐵三通|原規格=4吋×1.5吋|備註=原稿以接口數量記錄；正式規格以主管徑×支管徑表示。',105),
(128,128,N'WH-DY-A-R05-L04',NULL,2,N'660-DY-04|Row=128|ExcelRow=134|原稿=A-R05 P15|工程用語=鑄鐵三通|原規格=3吋×2吋|備註=原稿記錄為2吋×3吋；依主管徑×支管徑規則正規化為3吋×2吋',106),
(129,129,N'WH-DY-A-R05-L05',NULL,2,N'660-DY-04|Row=129|ExcelRow=135|原稿=A-R05 P16|工程用語=鑄鐵三通|原規格=6吋|備註=',107),
(130,130,N'WH-DY-A-R05-L05',NULL,2,N'660-DY-04|Row=130|ExcelRow=136|原稿=A-R05 P16|工程用語=鑄鐵三通|原規格=12吋×5吋|備註=',108),
(131,131,N'WH-DY-A-R05-L05',NULL,1,N'660-DY-04|Row=131|ExcelRow=137|原稿=A-R05 P16|工程用語=鑄鐵三通|原規格=12吋×8吋|備註=',109),
(132,132,N'WH-DY-A-R05-L05',NULL,1,N'660-DY-04|Row=132|ExcelRow=138|原稿=A-R05 P16|工程用語=鑄鐵三通|原規格=12吋|備註=',110),
(133,133,N'WH-DY-A-R05-L05',NULL,1,N'660-DY-04|Row=133|ExcelRow=139|原稿=A-R05 P16|工程用語=鑄鐵大小頭|原規格=12吋×8吋|備註=',111),
(134,134,N'WH-DY-A-R06-L01',N'BIN-0063',25,N'660-DY-04|Row=134|ExcelRow=140|原稿=A-R06 P01|工程用語=PVC 90°彎頭|原規格=2吋|備註=',112),
(135,135,N'WH-DY-A-R06-L01',N'BIN-0064',2,N'660-DY-04|Row=135|ExcelRow=141|原稿=A-R06 P02|工程用語=PVC 管接|原規格=4吋|備註=',113),
(136,136,N'WH-DY-A-R06-L01',N'BIN-0064',11,N'660-DY-04|Row=136|ExcelRow=142|原稿=A-R06 P02|工程用語=PVC 45°彎頭|原規格=|備註=此批11個確實未記錄規格；請現場確認是否可辨識實際尺寸，若無法辨識則以無規格資料保留。|現場待確認=11個PVC 45°彎頭是否可辨識實際尺寸',NULL),
(137,137,N'WH-DY-A-R06-L01',NULL,35,N'660-DY-04|Row=137|ExcelRow=143|原稿=A-R06 P03|工程用語=PVC 正T|原規格=2吋|備註=',114),
(138,138,N'WH-DY-B-R03-L01',NULL,4,N'660-DY-04|Row=138|ExcelRow=144|原稿=B-R01 P01|工程用語=網路線|原規格=Cat.6 / 1 Gbps|備註=PDF原記錄3箱；依現場照片確認為4箱',115),
(139,139,N'WH-DY-B-R03-L01',NULL,5,N'660-DY-04|Row=139|ExcelRow=145|原稿=B-R01 P01|工程用語=接電白鐵箱|原規格=|備註=此批不鏽鋼接電箱共有4種尺寸；目前實際尺寸尚未記錄，請工程師確認各筆尺寸／型式後再建立正式SKU。|現場待確認=不鏽鋼接電箱第1種尺寸／型式',NULL),
(140,140,N'WH-DY-B-R03-L02',NULL,2,N'660-DY-04|Row=140|ExcelRow=146|原稿=B-R01 P02|工程用語=接電白鐵箱 1|原規格=規格 1|備註=此批不鏽鋼接電箱共有4種尺寸；目前實際尺寸尚未記錄，請工程師確認各筆尺寸／型式後再建立正式SKU。|現場待確認=不鏽鋼接電箱第2種尺寸／型式',NULL),
(141,141,N'WH-DY-B-R03-L02',NULL,2,N'660-DY-04|Row=141|ExcelRow=147|原稿=B-R01 P02|工程用語=接電白鐵箱 2|原規格=規格 2|備註=此批不鏽鋼接電箱共有4種尺寸；目前實際尺寸尚未記錄，請工程師確認各筆尺寸／型式後再建立正式SKU。|現場待確認=不鏽鋼接電箱第3種尺寸／型式',NULL),
(142,142,N'WH-DY-B-R03-L02',NULL,1,N'660-DY-04|Row=142|ExcelRow=148|原稿=B-R01 P02|工程用語=接電白鐵箱 3|原規格=規格 3|備註=此批不鏽鋼接電箱共有4種尺寸；目前實際尺寸尚未記錄，請工程師確認各筆尺寸／型式後再建立正式SKU。|現場待確認=不鏽鋼接電箱第4種尺寸／型式',NULL),
(143,143,N'WH-DY-B-R03-L03',NULL,5,N'660-DY-04|Row=143|ExcelRow=149|原稿=B-R01 P03|工程用語=FRCV 950°C / 1.6mm × 1C|原規格=1.6 mm × 1C / 200m|備註=',116),
(144,144,N'WH-DY-B-R03-L03',NULL,3,N'660-DY-04|Row=144|ExcelRow=150|原稿=B-R01 P03|工程用語=PVC 絕緣電線|原規格=2.0 mm / 100m / 紅|備註=',117),
(145,145,N'WH-DY-B-R03-L03',NULL,6,N'660-DY-04|Row=145|ExcelRow=151|原稿=B-R01 P03|工程用語=FRCV 950°C / 1.6mm × 1C|原規格=1.6 mm × 1C / 200m / 白|備註=',118),
(146,146,N'WH-DY-B-R03-L03',NULL,3,N'660-DY-04|Row=146|ExcelRow=152|原稿=B-R01 P03|工程用語=PVC 絕緣電線|原規格=2.0 mm / 100m / 白|備註=',119),
(147,147,N'WH-DY-B-R03-L03',NULL,1,N'660-DY-04|Row=147|ExcelRow=153|原稿=B-R01 P03|工程用語=600V 聚氯乙烯絕緣電線|原規格=3.5 mm² / 100m|備註=',120),
(148,148,N'WH-DY-B-R03-L03',NULL,1,N'660-DY-04|Row=148|ExcelRow=154|原稿=B-R01 P03|工程用語=耐熱電纜 380°C|原規格=1.6 mm × 1C / 200m|備註=',121),
(149,149,N'WH-DY-B-R03-L03',NULL,1,N'660-DY-04|Row=149|ExcelRow=155|原稿=B-R01 P03|工程用語=FR-CV 950°C|原規格=5.5 mm² × 1C / 100m|備註=',122),
(150,150,N'WH-DY-B-R03-L03',NULL,1,N'660-DY-04|Row=150|ExcelRow=156|原稿=B-R01 P03|工程用語=RoHS / 600V / 2.0mm|原規格=2.0 mm|備註=原稿記錄為散裝，未提供可確認數量|包裝=散裝',123),
(151,151,N'WH-DY-B-R03-L04',NULL,3,N'660-DY-04|Row=151|ExcelRow=157|原稿=B-R01 P04|工程用語=HR-CV 380°C 遮蔽電纜|原規格=1.25 mm² × 2C / 200m / 黑|備註=',124),
(152,152,N'WH-DY-B-R03-L04',NULL,1,N'660-DY-04|Row=152|ExcelRow=158|原稿=B-R01 P04|工程用語=HR-CV 380°C 遮蔽電纜|原規格=1.25 mm² × 2C（1P）/ 200m / 黑|備註=',125),
(153,153,N'WH-DY-B-R03-L04',NULL,50,N'660-DY-04|Row=153|ExcelRow=159|原稿=B-R01 P04|工程用語=HR 1.25 mm² × 2C|原規格=1.25 mm² × 2C / 黑|備註=',126),
(154,154,N'WH-DY-B-R03-L04',NULL,30,N'660-DY-04|Row=154|ExcelRow=160|原稿=B-R01 P04|工程用語=HR-CV 380°C 遮蔽電纜|原規格=1.25 mm² × 2C（1P）/ 黑|備註=',127),
(155,155,N'WH-DY-B-R03-L04',NULL,1,N'660-DY-04|Row=155|ExcelRow=161|原稿=B-R01 P04|工程用語=FR-CV 950°C|原規格=3.5 mm² × 1C / 200m / 黑|備註=',128),
(156,156,N'WH-DY-B-R03-L04',NULL,1,N'660-DY-04|Row=156|ExcelRow=162|原稿=B-R01 P04|工程用語=HR / 2mm × 2C|原規格=2 mm × 2C / 黑|備註=原稿記錄為散裝，未提供可確認數量|包裝=散裝',129),
(157,157,N'WH-DY-B-R03-L04',NULL,4,N'660-DY-04|Row=157|ExcelRow=163|原稿=B-R01 P04|工程用語=FR-CV 950°C|原規格=5.5 mm² × 1C / 100m / 黑|備註=',130),
(158,158,N'WH-DY-B-R03-L05',NULL,152,N'660-DY-04|Row=158|ExcelRow=164|原稿=B-R01 P05|工程用語=接地線 PVC|原規格=60 mm² / 綠|備註=',131),
(159,159,N'WH-DY-B-R04-L03',NULL,4,N'660-DY-04|Row=159|ExcelRow=165|原稿=B-R02 P01|工程用語=PVC 綠|原規格=2.0 mm / 100m / 綠|備註=',132),
(160,160,N'WH-DY-B-R04-L03',NULL,1,N'660-DY-04|Row=160|ExcelRow=166|原稿=B-R02 P01|工程用語=PVC|原規格=5.5 mm / 100m / 綠|備註=',133),
(161,161,N'WH-DY-B-R04-L03',NULL,1,N'660-DY-04|Row=161|ExcelRow=167|原稿=B-R02 P01|工程用語=FR-CV 950°C|原規格=1.6 mm² × 1C / 200m / 紅|備註=原稿記錄為散裝，未提供可確認數量|包裝=散裝',134),
(162,162,N'WH-DY-B-R04-L03',NULL,3,N'660-DY-04|Row=162|ExcelRow=168|原稿=B-R02 P01|工程用語=AWM / UL 線|原規格=A+TCB+總地 / 300m|備註=',135),
(163,163,N'WH-DY-B-R04-L03',NULL,1,N'660-DY-04|Row=163|ExcelRow=169|原稿=B-R02 P01|工程用語=雙隔電腦線|原規格=200m / 藍|備註=',136),
(164,164,N'WH-DY-B-R05-L01',NULL,2,N'660-DY-04|Row=164|ExcelRow=170|原稿=B-R03 P01|工程用語=金屬軟管|原規格=2吋 / 50m|備註=',137),
(165,165,N'WH-DY-B-R05-L01',NULL,1,N'660-DY-04|Row=165|ExcelRow=171|原稿=B-R03 P01|工程用語=金屬軟管|原規格=1吋 / 50m|備註=',138),
(166,166,N'WH-DY-B-R05-L01',NULL,1,N'660-DY-04|Row=166|ExcelRow=172|原稿=B-R03 P01|工程用語=金屬軟管|原規格=1-1/4吋 / 50m|備註=原稿規格為1.2吋 / 50m，已正規化為1-1/4吋 / 50m；仍請工程師確認實際管徑。|現場待確認=確認金屬軟管實際管徑',139),
(167,167,N'WH-DY-B-R05-L01',NULL,2,N'660-DY-04|Row=167|ExcelRow=173|原稿=B-R03 P01|工程用語=金屬軟管|原規格=2.5吋 / 10m|備註=原稿50M已劃除，最終記錄為10M。',140),
(168,168,N'WH-DY-B-R05-L02',N'BIN-0080',52,N'660-DY-04|Row=168|ExcelRow=174|原稿=B-R03 P02|工程用語=白鐵八角盒／6cm／3孔6分|原規格=6 cm / 3孔3/4吋|備註=原稿規格為6cm / 3孔6分；6分依既定規則正規化為3/4吋。',141),
(169,169,N'WH-DY-B-R05-L03',N'BIN-0081',20,N'660-DY-04|Row=169|ExcelRow=175|原稿=B-R03 P03|工程用語=白鐵八角盒／5cm／6孔3分|原規格=5 cm / 6孔3/4吋|備註=原稿規格為5cm / 6孔3分；已確認為6個出線孔、孔徑3/4吋（約22mm規格）。',142),
(170,170,N'WH-DY-B-R05-L03',N'BIN-0081',20,N'660-DY-04|Row=170|ExcelRow=176|原稿=B-R03 P03|工程用語=白鐵單連盒／1吋|原規格=1吋|備註=',143),
(171,171,N'WH-DY-B-R05-L02',N'BIN-0082',47,N'660-DY-04|Row=171|ExcelRow=177|原稿=B-R03 P04|工程用語=白鐵單連盒／6分|原規格=3/4吋|備註=原稿規格為6分，依既定規則正規化為3/4吋；原稿數量有塗改，最終記錄為47。',144),
(172,172,N'WH-DY-B-R05-L02',N'BIN-0083',21,N'660-DY-04|Row=172|ExcelRow=178|原稿=B-R03 P05|工程用語=熱浸單連盒／6分3L|原規格=1-Gang / 3孔 / 3/4吋|備註=工程用語：熱浸單連盒／6分3L。正式屬性：型式=1-Gang（單聯）、孔數=3、孔徑=3/4吋、表面處理=熱浸鍍鋅；材質本體留空。',145),
(173,173,N'WH-DY-B-R05-L03',N'BIN-0084',57,N'660-DY-04|Row=173|ExcelRow=179|原稿=B-R03 P06|工程用語=白鐵八角盒／6分／8cm|原規格=3/4吋 / 8 cm|備註=原稿規格為6分 / 8cm；6分依既定規則正規化為3/4吋。',146),
(174,174,N'WH-DY-B-R05-L03',N'BIN-0085',50,N'660-DY-04|Row=174|ExcelRow=180|原稿=B-R03 P07|工程用語=白鐵八角盒／雙開口／8cm|原規格=8 cm|備註=',147),
(175,175,N'WH-DY-B-R05-L03',N'BIN-0086',80,N'660-DY-04|Row=175|ExcelRow=181|原稿=B-R03 P08|工程用語=白鐵八角盒／4分孔／6cm|原規格=1/2吋孔 / 6 cm|備註=原稿規格為4分孔 / 6cm；4分依既定規則正規化為1/2吋。',148),
(176,176,N'WH-DY-B-R05-L03',N'BIN-0087',45,N'660-DY-04|Row=176|ExcelRow=182|原稿=B-R03 P09|工程用語=白鐵八角盒／6分孔／8cm深|原規格=3/4吋孔 / 8 cm|備註=原稿為6分孔／8cm深；6分依既定規則正規化為3/4吋孔。「深」為原稿描述，正式規格保留尺寸8 cm。',146),
(177,177,N'WH-DY-C-R01-L01',N'BIN-0104',24,N'660-DY-04|Row=177|ExcelRow=183|原稿=C-R01 P01|工程用語=白鐵管束|原規格=6吋|備註=',149),
(178,178,N'WH-DY-C-R01-L01',NULL,14,N'660-DY-04|Row=178|ExcelRow=184|原稿=C-R01 P02|工程用語=白鐵管束（CIP管）|原規格=6吋|備註=原稿 BinCode 未確認，暫留空。',150),
(179,179,N'WH-DY-C-R01-L01',N'BIN-0105',18,N'660-DY-04|Row=179|ExcelRow=185|原稿=C-R01 P03|工程用語=白鐵管束（CIP管）|原規格=6吋|備註=',150),
(180,180,N'WH-DY-C-R01-L01',N'BIN-0106',21,N'660-DY-04|Row=180|ExcelRow=186|原稿=C-R01 P04|工程用語=鑄鐵90度彎頭|原規格=2吋|備註=',151),
(181,181,N'WH-DY-C-R01-L02',N'BIN-0107',84,N'660-DY-04|Row=181|ExcelRow=187|原稿=C-R01 P05|工程用語=鑄鐵90度彎頭|原規格=1吋|備註=',152),
(182,182,N'WH-DY-C-R01-L02',N'BIN-0108',82,N'660-DY-04|Row=182|ExcelRow=188|原稿=C-R01 P06|工程用語=鑄鐵三通／2''×1''|原規格=2吋 × 1吋|備註=',103),
(183,183,N'WH-DY-C-R01-L04',N'BIN-0113',41,N'660-DY-04|Row=183|ExcelRow=189|原稿=C-R01 P07|工程用語=機械接頭|原規格=3吋|備註=',153),
(184,184,N'WH-DY-C-R01-L04',N'BIN-0114',8,N'660-DY-04|Row=184|ExcelRow=190|原稿=C-R01 P09|工程用語=機械接頭|原規格=4吋|備註=',154),
(185,185,N'WH-DY-C-R01-L04',N'BIN-0114',18,N'660-DY-04|Row=185|ExcelRow=191|原稿=C-R01 P09|工程用語=機械接頭|原規格=6吋|備註=',155),
(186,186,N'WH-DY-C-R01-L05',N'BIN-0116',134,N'660-DY-04|Row=186|ExcelRow=192|原稿=C-R01 P10|工程用語=白鐵 U 環|原規格=1-1/4吋|備註=原稿規格為1.2吋，已正規化為1-1/4吋；仍請工程師確認實際尺寸。|現場待確認=確認不鏽鋼U型環實際尺寸',156),
(187,187,N'WH-DY-C-R02-L01',N'BIN-0129',52,N'660-DY-04|Row=187|ExcelRow=193|原稿=C-R02 P01|工程用語=白鐵管束|原規格=4吋|備註=',157),
(188,188,N'WH-DY-C-R02-L01',N'BIN-0120',57,N'660-DY-04|Row=188|ExcelRow=194|原稿=C-R02 P02|工程用語=白鐵束環|原規格=4吋|備註=',157),
(189,189,N'WH-DY-C-R02-L01',N'BIN-0121',14,N'660-DY-04|Row=189|ExcelRow=195|原稿=C-R02 P03|工程用語=白鐵束環|原規格=4吋|備註=',157),
(190,190,N'WH-DY-C-R02-L01',N'BIN-0121',27,N'660-DY-04|Row=190|ExcelRow=196|原稿=C-R02 P03|工程用語=白鐵束環|原規格=2吋|備註=',158),
(191,191,N'WH-DY-C-R02-L02',N'BIN-0122',57,N'660-DY-04|Row=191|ExcelRow=197|原稿=C-R02 P04|工程用語=正三通／鑄鐵|原規格=1吋|備註=',159),
(192,192,N'WH-DY-C-R02-L04',N'BIN-0131',20,N'660-DY-04|Row=192|ExcelRow=198|原稿=C-R02 P05|工程用語=機械接頭|原規格=6吋|備註=',155),
(193,193,N'WH-DY-C-R02-L04',N'BIN-0132',20,N'660-DY-04|Row=193|ExcelRow=199|原稿=C-R02 P06|工程用語=機械接頭|原規格=6吋|備註=',155),
(194,194,N'WH-DY-C-R02-L04',N'BIN-0133',20,N'660-DY-04|Row=194|ExcelRow=200|原稿=C-R02 P07|工程用語=機械接頭|原規格=6吋|備註=',155),
(195,195,N'WH-DY-C-R02-L04',N'BIN-0134',15,N'660-DY-04|Row=195|ExcelRow=201|原稿=C-R02 P08|工程用語=機械接頭|原規格=6吋|備註=',155),
(196,196,N'WH-DY-C-R02-L04',N'BIN-0134',14,N'660-DY-04|Row=196|ExcelRow=202|原稿=C-R02 P08|工程用語=機械接頭|原規格=3吋|備註=',153),
(197,197,N'WH-DY-C-R02-L04',N'BIN-0136',32,N'660-DY-04|Row=197|ExcelRow=203|原稿=C-R02 P09|工程用語=雙層吊架|原規格=2.5吋|備註=',160),
(198,198,N'WH-DY-C-R02-L04',N'BIN-0136',57,N'660-DY-04|Row=198|ExcelRow=204|原稿=C-R02 P09|工程用語=雙層吊架|原規格=1-1/4吋|備註=原稿規格為1.2吋，已正規化為1-1/4吋；正式資料先採1-1/4吋，仍請工程師確認實際尺寸。|現場待確認=確認雙層吊架實際尺寸',161),
(199,199,N'WH-DY-C-R02-L05',N'BIN-0137',7,N'660-DY-04|Row=199|ExcelRow=205|原稿=C-R02 P10|工程用語=雙層吊架（熱浸）|原規格=5吋|備註=規格=5吋；表面處理=熱浸鍍鋅；材質本體留空。',162),
(200,200,N'WH-DY-C-R02-L05',N'BIN-0137',9,N'660-DY-04|Row=200|ExcelRow=206|原稿=C-R02 P10|工程用語=雙層吊架（熱浸）|原規格=4吋|備註=規格=4吋；表面處理=熱浸鍍鋅；材質本體留空。',163),
(201,201,N'WH-DY-C-R02-L05',N'BIN-0138',33,N'660-DY-04|Row=201|ExcelRow=207|原稿=C-R02 P11|工程用語=雙層吊掛|原規格=6吋|備註=',164);
INSERT #Plan(PlanId,OldSkuId,ProductId,BaseUnitId) VALUES
(1,14,7,1),
(2,30,13,1),
(3,31,13,1),
(4,32,14,1),
(5,116,44,9),
(6,117,45,9),
(7,118,44,9),
(8,119,45,9),
(9,120,46,9),
(10,121,47,9),
(11,122,48,9),
(12,124,50,9),
(13,125,51,9),
(14,128,48,9),
(15,130,48,9),
(16,132,45,9),
(17,133,45,9),
(18,134,48,5),
(19,135,55,9),
(20,136,56,9),
(21,137,57,9),
(22,138,57,9),
(23,139,57,9),
(24,140,57,9),
(25,141,58,1),
(26,142,58,1),
(27,146,58,1),
(28,147,61,1),
(29,148,58,1),
(30,NULL,24,1);
INSERT #PlanSource(PlanId,SourceNo) VALUES
(1,26),
(2,47),
(2,48),
(3,49),
(4,50),
(5,143),
(6,144),
(7,145),
(8,146),
(9,147),
(10,148),
(11,149),
(12,151),
(13,152),
(14,155),
(15,157),
(16,159),
(17,160),
(18,161),
(19,162),
(20,163),
(21,164),
(22,165),
(23,166),
(24,167),
(25,168),
(26,169),
(27,173),
(27,176),
(28,174),
(29,175),
(30,136);
INSERT #Desired(PlanId,AttributeCode,ValueText,ValueNumber) VALUES
(1,N'PORT1_IN',NULL,1.250000),
(2,N'MATERIAL',N'熱浸鍍鋅',NULL),
(2,N'SIZE_MM',NULL,45.000000),
(3,N'MATERIAL',N'熱浸鍍鋅',NULL),
(3,N'SIZE_MM',NULL,25.000000),
(4,N'MATERIAL',N'熱浸鍍鋅',NULL),
(4,N'SIZE_MM',NULL,42),
(5,N'CORES',NULL,1.000000),
(5,N'LENGTH_MM',NULL,200000.000000),
(5,N'TEMPERATURE',NULL,950.000000),
(5,N'WIRE_MM',NULL,1.600000),
(6,N'COLOR',N'紅色',NULL),
(6,N'LENGTH_MM',NULL,100000.000000),
(6,N'MATERIAL',N'PVC',NULL),
(6,N'WIRE_MM',NULL,2.000000),
(7,N'COLOR',N'白色',NULL),
(7,N'CORES',NULL,1.000000),
(7,N'LENGTH_MM',NULL,200000.000000),
(7,N'MATERIAL',N'PVC',NULL),
(7,N'TEMPERATURE',NULL,950.000000),
(7,N'WIRE_MM',NULL,1.600000),
(8,N'COLOR',N'白色',NULL),
(8,N'LENGTH_MM',NULL,100000.000000),
(8,N'MATERIAL',N'PVC',NULL),
(8,N'WIRE_MM',NULL,2.000000),
(9,N'AREA_MM2',NULL,3.500000),
(9,N'LENGTH_MM',NULL,100000.000000),
(9,N'MATERIAL',N'PVC',NULL),
(9,N'VOLTAGE',NULL,600.000000),
(10,N'CORES',NULL,1.000000),
(10,N'LENGTH_MM',NULL,200000.000000),
(10,N'TEMPERATURE',NULL,380.000000),
(10,N'WIRE_MM',NULL,1.600000),
(11,N'AREA_MM2',NULL,5.500000),
(11,N'CORES',NULL,1.000000),
(11,N'LENGTH_MM',NULL,100000.000000),
(11,N'TEMPERATURE',NULL,950.000000),
(12,N'AREA_MM2',NULL,1.250000),
(12,N'COLOR',N'黑色',NULL),
(12,N'CORES',NULL,2.000000),
(12,N'LENGTH_MM',NULL,200000.000000),
(12,N'TEMPERATURE',NULL,380.000000),
(13,N'AREA_MM2',NULL,1.250000),
(13,N'COLOR',N'黑色',NULL),
(13,N'CORES',NULL,2.000000),
(13,N'LENGTH_MM',NULL,200000.000000),
(13,N'PAIRS',NULL,1.000000),
(13,N'TEMPERATURE',NULL,380.000000),
(14,N'AREA_MM2',NULL,3.500000),
(14,N'COLOR',N'黑色',NULL),
(14,N'CORES',NULL,1.000000),
(14,N'LENGTH_MM',NULL,200000.000000),
(14,N'TEMPERATURE',NULL,950.000000),
(15,N'AREA_MM2',NULL,5.500000),
(15,N'COLOR',N'黑色',NULL),
(15,N'CORES',NULL,1.000000),
(15,N'LENGTH_MM',NULL,100000.000000),
(15,N'TEMPERATURE',NULL,950.000000),
(16,N'COLOR',N'綠色',NULL),
(16,N'LENGTH_MM',NULL,100000.000000),
(16,N'MATERIAL',N'PVC',NULL),
(16,N'WIRE_MM',NULL,2.000000),
(17,N'COLOR',N'綠色',NULL),
(17,N'LENGTH_MM',NULL,100000.000000),
(17,N'MATERIAL',N'PVC',NULL),
(17,N'WIRE_MM',NULL,5.500000),
(18,N'AREA_MM2',NULL,1.600000),
(18,N'COLOR',N'紅色',NULL),
(18,N'CORES',NULL,1.000000),
(18,N'LENGTH_MM',NULL,200000.000000),
(18,N'TEMPERATURE',NULL,950.000000),
(19,N'FORM',N'A+TCB+總地',NULL),
(19,N'LENGTH_MM',NULL,300000.000000),
(20,N'COLOR',N'藍色',NULL),
(20,N'LENGTH_MM',NULL,200000.000000),
(21,N'LENGTH_MM',NULL,50000.000000),
(21,N'MATERIAL',N'金屬',NULL),
(21,N'PORT1_IN',NULL,2.000000),
(22,N'LENGTH_MM',NULL,50000.000000),
(22,N'MATERIAL',N'金屬',NULL),
(22,N'PORT1_IN',NULL,1.000000),
(23,N'LENGTH_MM',NULL,50000.000000),
(23,N'MATERIAL',N'金屬',NULL),
(23,N'PORT1_IN',NULL,1.250000),
(24,N'LENGTH_MM',NULL,10000.000000),
(24,N'MATERIAL',N'金屬',NULL),
(24,N'PORT1_IN',NULL,2.500000),
(25,N'HOLE_IN',NULL,0.750000),
(25,N'HOLES',NULL,3.000000),
(25,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(25,N'SIZE_MM',NULL,60.000000),
(26,N'HOLE_IN',NULL,0.750000),
(26,N'HOLES',NULL,6.000000),
(26,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(26,N'SIZE_MM',NULL,50.000000),
(27,N'HOLE_IN',NULL,0.750000),
(27,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(27,N'SIZE_MM',NULL,80.000000),
(28,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(28,N'SIZE_MM',NULL,80.000000),
(29,N'HOLE_IN',NULL,0.500000),
(29,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(29,N'SIZE_MM',NULL,60.000000),
(30,N'PORT1_IN',NULL,4),
(30,N'ANGLE',NULL,45),
(30,N'MATERIAL',N'PVC',NULL);
INSERT #OldAttribute(PlanId,AttributeCode,ValueText,ValueNumber) VALUES
(1,N'PORT1_IN',NULL,1.250000),
(2,N'MATERIAL',N'熱浸鍍鋅',NULL),
(2,N'SIZE_CM',NULL,4.500000),
(3,N'MATERIAL',N'熱浸鍍鋅',NULL),
(3,N'SIZE_CM',NULL,2.500000),
(4,N'MATERIAL',N'熱浸鍍鋅',NULL),
(5,N'CORES',NULL,1.000000),
(5,N'LENGTH_M',NULL,200.000000),
(5,N'TEMPERATURE',NULL,950.000000),
(5,N'WIRE_MM',NULL,1.600000),
(6,N'COLOR',N'紅色',NULL),
(6,N'LENGTH_M',NULL,100.000000),
(6,N'MATERIAL',N'PVC',NULL),
(6,N'WIRE_MM',NULL,2.000000),
(7,N'COLOR',N'白色',NULL),
(7,N'CORES',NULL,1.000000),
(7,N'LENGTH_M',NULL,200.000000),
(7,N'MATERIAL',N'PVC',NULL),
(7,N'TEMPERATURE',NULL,950.000000),
(7,N'WIRE_MM',NULL,1.600000),
(8,N'COLOR',N'白色',NULL),
(8,N'LENGTH_M',NULL,100.000000),
(8,N'MATERIAL',N'PVC',NULL),
(8,N'WIRE_MM',NULL,2.000000),
(9,N'AREA_MM2',NULL,3.500000),
(9,N'LENGTH_M',NULL,100.000000),
(9,N'MATERIAL',N'PVC',NULL),
(9,N'VOLTAGE',NULL,600.000000),
(10,N'CORES',NULL,1.000000),
(10,N'LENGTH_M',NULL,200.000000),
(10,N'TEMPERATURE',NULL,380.000000),
(10,N'WIRE_MM',NULL,1.600000),
(11,N'AREA_MM2',NULL,5.500000),
(11,N'CORES',NULL,1.000000),
(11,N'LENGTH_M',NULL,100.000000),
(11,N'TEMPERATURE',NULL,950.000000),
(12,N'AREA_MM2',NULL,1.250000),
(12,N'COLOR',N'黑色',NULL),
(12,N'CORES',NULL,2.000000),
(12,N'LENGTH_M',NULL,200.000000),
(12,N'TEMPERATURE',NULL,380.000000),
(13,N'AREA_MM2',NULL,1.250000),
(13,N'COLOR',N'黑色',NULL),
(13,N'CORES',NULL,2.000000),
(13,N'LENGTH_M',NULL,200.000000),
(13,N'PAIRS',NULL,1.000000),
(13,N'TEMPERATURE',NULL,380.000000),
(14,N'AREA_MM2',NULL,3.500000),
(14,N'COLOR',N'黑色',NULL),
(14,N'CORES',NULL,1.000000),
(14,N'LENGTH_M',NULL,200.000000),
(14,N'TEMPERATURE',NULL,950.000000),
(15,N'AREA_MM2',NULL,5.500000),
(15,N'COLOR',N'黑色',NULL),
(15,N'CORES',NULL,1.000000),
(15,N'LENGTH_M',NULL,100.000000),
(15,N'TEMPERATURE',NULL,950.000000),
(16,N'COLOR',N'綠色',NULL),
(16,N'LENGTH_M',NULL,100.000000),
(16,N'MATERIAL',N'PVC',NULL),
(16,N'WIRE_MM',NULL,2.000000),
(17,N'COLOR',N'綠色',NULL),
(17,N'LENGTH_M',NULL,100.000000),
(17,N'MATERIAL',N'PVC',NULL),
(17,N'WIRE_MM',NULL,5.500000),
(18,N'AREA_MM2',NULL,1.600000),
(18,N'COLOR',N'紅色',NULL),
(18,N'CORES',NULL,1.000000),
(18,N'LENGTH_M',NULL,200.000000),
(18,N'TEMPERATURE',NULL,950.000000),
(19,N'FORM',N'A+TCB+總地',NULL),
(19,N'LENGTH_M',NULL,300.000000),
(20,N'COLOR',N'藍色',NULL),
(20,N'LENGTH_M',NULL,200.000000),
(21,N'LENGTH_M',NULL,50.000000),
(21,N'MATERIAL',N'金屬',NULL),
(21,N'PORT1_IN',NULL,2.000000),
(22,N'LENGTH_M',NULL,50.000000),
(22,N'MATERIAL',N'金屬',NULL),
(22,N'PORT1_IN',NULL,1.000000),
(23,N'LENGTH_M',NULL,50.000000),
(23,N'MATERIAL',N'金屬',NULL),
(23,N'PORT1_IN',NULL,1.250000),
(24,N'LENGTH_M',NULL,10.000000),
(24,N'MATERIAL',N'金屬',NULL),
(24,N'PORT1_IN',NULL,2.500000),
(25,N'HOLE_IN',NULL,0.750000),
(25,N'HOLES',NULL,3.000000),
(25,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(25,N'SIZE_CM',NULL,6.000000),
(26,N'HOLE_IN',NULL,0.750000),
(26,N'HOLES',NULL,6.000000),
(26,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(26,N'SIZE_CM',NULL,5.000000),
(27,N'HOLE_IN',NULL,0.750000),
(27,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(27,N'SIZE_CM',NULL,8.000000),
(28,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(28,N'SIZE_CM',NULL,8.000000),
(29,N'HOLE_IN',NULL,0.500000),
(29,N'MATERIAL',N'不鏽鋼（白鐵）',NULL),
(29,N'SIZE_CM',NULL,6.000000);

BEGIN TRY
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRANSACTION;
 IF (SELECT COUNT(*) FROM inv.Warehouse WITH(UPDLOCK,HOLDLOCK) WHERE WarehouseCode=N'WH-DY' AND IsActive=1)<>1
  THROW 51663,N'Expected exactly one active WH-DY warehouse.',1;
 SELECT @WarehouseId=Id FROM inv.Warehouse WHERE WarehouseCode=N'WH-DY' AND IsActive=1;
 IF (SELECT COUNT(*) FROM inv.OpeningBalanceBatch WITH(UPDLOCK,HOLDLOCK) WHERE BatchCode=@BatchCode)<>1
  THROW 51663,N'Existing batch missing or ambiguous. Never create another batch.',1;
 SELECT @BatchId=Id FROM inv.OpeningBalanceBatch WHERE BatchCode=@BatchCode;
 IF EXISTS(SELECT 1 FROM log.AuditLog WHERE Action=N'DataCorrection' AND TargetType=N'OpeningBalanceBatch'
  AND TargetCode=@BatchCode AND Summary=N'660 R07 correction completed') SET @Done=1;
 IF NOT EXISTS(SELECT 1 FROM inv.OpeningBalanceBatch WHERE Id=@BatchId AND WarehouseId=@WarehouseId AND BatchType=N'INITIAL'
  AND (Status IN(N'Draft',N'Reviewing') OR (Status=N'ReadyToPost' AND @Done=1)) AND PostedAt IS NULL AND PostedBy IS NULL)
  THROW 51663,N'Batch is not an unposted Draft/Reviewing WH-DY INITIAL batch.',1;
 IF EXISTS(SELECT 1 FROM inv.InventoryTransaction WITH(UPDLOCK,HOLDLOCK) WHERE OpeningBalanceBatchId=@BatchId)
  OR EXISTS(SELECT 1 FROM inv.InventoryLot WHERE SourceType=N'OpeningBalance' AND SourceReference=@BatchCode)
  OR EXISTS(SELECT 1 FROM inv.OpeningBalanceItem WHERE OpeningBalanceBatchId=@BatchId AND (InventoryLotId IS NOT NULL OR Status=N'Posted'))
  THROW 51663,N'Formal source ledger/lot already exists; correction refused.',1;
 IF EXISTS(SELECT 1 FROM inv.OpeningBalanceBatch WHERE WarehouseId=@WarehouseId AND BatchType=N'INITIAL' AND Status IN(N'Posted',N'Reversed'))
  THROW 51663,N'Warehouse already has a posted/reversed INITIAL batch.',1;
 IF (SELECT COUNT(*) FROM inv.OpeningBalanceItem WITH(UPDLOCK,HOLDLOCK) WHERE OpeningBalanceBatchId=@BatchId)<>201
  THROW 51663,N'Expected 201 existing source items.',1;
 -- Full exact provenance + source number + Id + quantity + storage guard; no fuzzy UPDATE.
 IF EXISTS(SELECT 1 FROM #Manifest m WHERE (SELECT COUNT(*) FROM inv.OpeningBalanceItem i
  JOIN inv.WarehouseLocation l ON l.Id=i.WarehouseLocationId
  LEFT JOIN inv.WarehouseBin b ON b.Id=i.BinId
  WHERE i.Id=m.ItemId AND i.OpeningBalanceBatchId=@BatchId AND i.WarehouseId=@WarehouseId
   AND i.SourceDescription COLLATE Latin1_General_100_BIN2=m.SourceDescription COLLATE Latin1_General_100_BIN2
   AND DATALENGTH(i.SourceDescription)=DATALENGTH(m.SourceDescription)
   AND l.WarehouseId=@WarehouseId AND l.LocationCode=m.LocationCode AND l.LocationType=N'Level' AND l.IsActive=1
   AND ISNULL(b.BinCode,N'')=ISNULL(m.BinCode,N'')
   AND (m.BinCode IS NULL OR (b.IsActive=1 AND b.Status=N'Active' AND b.CurrentWarehouseLocationId=i.WarehouseLocationId))
   AND i.AvailableQuantity=m.Qty AND i.PendingInspectionQuantity=0 AND i.DamagedQuantity=0 AND i.ScrapQuantity=0
   AND i.InventoryLotId IS NULL AND i.Status IN(N'Draft',N'PendingReview',N'Confirmed',N'Excluded'))<>1)
  THROW 51663,N'Exact item/source/quantity/storage mismatch. Stop and review; no overwrite.',1;
 -- Unchanged source rows must retain their original SKU; updated plans are verified below.
 IF EXISTS(SELECT 1 FROM #Manifest m JOIN inv.OpeningBalanceItem i ON i.Id=m.ItemId
  WHERE NOT EXISTS(SELECT 1 FROM #PlanSource ps WHERE ps.SourceNo=m.SourceNo)
   AND ISNULL(i.ProductSkuId,0)<>ISNULL(m.OldSkuId,0))
  THROW 51663,N'Unexpected SKU mapping outside correction plan.',1;
 IF @Done=0
 BEGIN
  IF EXISTS(SELECT 1 FROM #Manifest m JOIN inv.OpeningBalanceItem i ON i.Id=m.ItemId WHERE ISNULL(i.ProductSkuId,0)<>ISNULL(m.OldSkuId,0))
   THROW 51663,N'Existing SKU mapping changed since supplied DB truth.',1;
  IF EXISTS(SELECT 1 FROM inv.OpeningBalanceItem WHERE OpeningBalanceBatchId=@BatchId AND Status NOT IN(N'Draft',N'PendingReview'))
   THROW 51663,N'Workflow already reviewed or excluded outside this correction; inspect before modifying.',1;
  SELECT @OldJson=(SELECT
   JSON_QUERY((SELECT * FROM inv.OpeningBalanceItem WHERE OpeningBalanceBatchId=@BatchId ORDER BY Id FOR JSON PATH,INCLUDE_NULL_VALUES)) AS Items,
   JSON_QUERY((SELECT * FROM prd.Product WHERE Id IN(SELECT ProductId FROM #Plan) ORDER BY Id FOR JSON PATH,INCLUDE_NULL_VALUES)) AS Products,
   JSON_QUERY((SELECT * FROM prd.ProductSku WHERE ProductId IN(SELECT ProductId FROM #Plan) ORDER BY Id FOR JSON PATH,INCLUDE_NULL_VALUES)) AS Skus,
   JSON_QUERY((SELECT * FROM prd.ProductAttributeValue WHERE ProductId IN(SELECT ProductId FROM #Plan) ORDER BY Id FOR JSON PATH,INCLUDE_NULL_VALUES)) AS Attributes,
   JSON_QUERY((SELECT * FROM prd.ProductAttribute ORDER BY Id FOR JSON PATH,INCLUDE_NULL_VALUES)) AS AttributeDefinitions,
   JSON_QUERY((SELECT * FROM prd.ProductAlias WHERE ProductId=7 ORDER BY Id FOR JSON PATH,INCLUDE_NULL_VALUES)) AS EngineeringAliases,
   JSON_QUERY((SELECT * FROM prd.CategoryAttribute WHERE ProductCategoryId IN(SELECT p.ProductCategoryId FROM prd.Product p JOIN #Plan sp ON sp.ProductId=p.Id)
    ORDER BY ProductCategoryId,ProductAttributeId FOR JSON PATH,INCLUDE_NULL_VALUES)) AS CategoryAttributes
   FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 END;
 -- Attribute definitions are master DATA, not schema. Never reinterpret shared SIZE_CM / LENGTH_M.
 IF (SELECT COUNT(*) FROM cmn.Unit WHERE UnitCode=N'MM' AND IsActive=1)<>1 THROW 51663,N'Expected active MM unit.',1;
 DECLARE @MmId int=(SELECT Id FROM cmn.Unit WHERE UnitCode=N'MM' AND IsActive=1);
 IF EXISTS(SELECT 1 FROM prd.ProductAttribute WHERE AttributeCode IN(N'SIZE_MM',N'LENGTH_MM')
  AND (DataType<>N'Number' OR UnitId IS NULL OR UnitId<>@MmId OR IsActive=0))
  THROW 51663,N'Existing mm attribute definition conflicts.',1;
 IF @Done=0
 BEGIN
  INSERT prd.ProductAttribute(AttributeCode,AttributeName,DataType,UnitId,IsFilterable,IsComparable,SortOrder,IsActive)
  SELECT v.Code,v.Name,N'Number',@MmId,1,1,v.SortOrder,1
  FROM (VALUES(N'SIZE_MM',N'尺寸',50),(N'LENGTH_MM',N'長度',60)) v(Code,Name,SortOrder)
  WHERE NOT EXISTS(SELECT 1 FROM prd.ProductAttribute a WHERE a.AttributeCode=v.Code);
 END;
 IF EXISTS(SELECT 1 FROM #Desired d WHERE (SELECT COUNT(*) FROM prd.ProductAttribute a WHERE a.AttributeCode=d.AttributeCode AND a.IsActive=1)<>1)
  THROW 51663,N'Desired attribute is missing/ambiguous/inactive.',1;
 -- Exact product identity is anchored by existing item/SKU data, not by a LIKE name match.
 IF (SELECT COUNT(*) FROM prd.Product WHERE ProductName IN(N'外牙護口',N'外牙護套'))<>1
  OR NOT EXISTS(SELECT 1 FROM prd.Product WHERE Id=7 AND ProductName IN(N'外牙護口',N'外牙護套') AND IsActive=1)
  THROW 51663,N'Expected one unambiguous source Product for 外牙護套.',1;
 IF @Done=0 AND EXISTS(SELECT 1 FROM prd.Product WHERE Id=7 AND ProductName=N'外牙護口')
 BEGIN
  IF EXISTS(SELECT 1 FROM inv.OpeningBalanceItem i JOIN prd.ProductSku sk ON sk.Id=i.ProductSkuId WHERE sk.ProductId=7 AND i.OpeningBalanceBatchId<>@BatchId)
   OR EXISTS(SELECT 1 FROM inv.InventoryLot l JOIN prd.ProductSku sk ON sk.Id=l.ProductSkuId WHERE sk.ProductId=7)
   THROW 51663,N'Product rename affects another workflow/formal lot; correction refused.',1;
  UPDATE prd.Product SET ProductName=N'外牙護套',UpdatedAt=@Now,UpdatedBy=@Actor WHERE Id=7 AND ProductName=N'外牙護口';
 END;
 IF NOT EXISTS(SELECT 1 FROM prd.Product WHERE Id=7 AND ProductName=N'外牙護套') THROW 51663,N'Corrected product name missing.',1;
 IF (SELECT COUNT(*) FROM prd.ProductAlias WHERE ProductId=7 AND AliasName=N'外牙護口')>1 THROW 51663,N'Ambiguous engineering alias.',1;
 IF @Done=0 AND NOT EXISTS(SELECT 1 FROM prd.ProductAlias WHERE ProductId=7 AND AliasName=N'外牙護口')
  INSERT prd.ProductAlias(ProductId,AliasName,AliasType,IsActive,CreatedAt) VALUES(7,N'外牙護口',N'Engineering',1,@Now);
 IF NOT EXISTS(SELECT 1 FROM prd.ProductAlias WHERE ProductId=7 AND AliasName=N'外牙護口' AND AliasType=N'Engineering' AND IsActive=1)
  THROW 51663,N'Engineering alias conflicts or is inactive.',1;
 DECLARE @PlanId int,@OldSkuId int,@ProductId int,@UnitId int,@TargetSkuId int,@ProductCode nvarchar(50),@SkuCode nvarchar(80),@Next int;
 DECLARE @ProductName nvarchar(200),@Display nvarchar(max),@Default bit,@NeedsChange bit;
 DECLARE plans CURSOR LOCAL FAST_FORWARD FOR SELECT PlanId,OldSkuId,ProductId,BaseUnitId FROM #Plan ORDER BY PlanId;
 OPEN plans;FETCH NEXT FROM plans INTO @PlanId,@OldSkuId,@ProductId,@UnitId;
 WHILE @@FETCH_STATUS=0
 BEGIN
  IF NOT EXISTS(SELECT 1 FROM prd.Product p JOIN prd.ProductInternalProfile ip ON ip.ProductId=p.Id JOIN cmn.Unit u ON u.Id=@UnitId
   WHERE p.Id=@ProductId AND p.IsActive=1 AND ip.IsStockItem=1 AND ip.IsSerialManaged=0 AND u.IsActive=1)
   THROW 51663,N'Correction Product/profile/base unit is unavailable.',1;
  -- Compare complete typed identity, normalizing only cm/m to mm. More than one equivalent is ambiguous.
  DELETE FROM #Match;
  INSERT #Match SELECT sk.Id FROM prd.ProductSku sk WITH(UPDLOCK,HOLDLOCK)
  WHERE sk.ProductId=@ProductId AND sk.BaseUnitId=@UnitId AND sk.ManufacturerPartNumber IS NULL
   AND NOT EXISTS(SELECT 1 FROM prd.ProductAttributeValue av WHERE av.ProductSkuId=sk.Id AND (av.ValueBoolean IS NOT NULL OR av.ValueDate IS NOT NULL))
   AND NOT EXISTS(SELECT d.AttributeCode,d.ValueText,d.ValueNumber FROM #Desired d WHERE d.PlanId=@PlanId
    EXCEPT SELECT CASE a.AttributeCode WHEN N'SIZE_CM' THEN N'SIZE_MM' WHEN N'LENGTH_M' THEN N'LENGTH_MM' ELSE a.AttributeCode END,
     av.ValueText,CONVERT(decimal(18,6),av.ValueNumber*CASE a.AttributeCode WHEN N'SIZE_CM' THEN 10 WHEN N'LENGTH_M' THEN 1000 ELSE 1 END)
    FROM prd.ProductAttributeValue av JOIN prd.ProductAttribute a ON a.Id=av.ProductAttributeId WHERE av.ProductSkuId=sk.Id AND av.ProductId=@ProductId)
   AND NOT EXISTS(SELECT CASE a.AttributeCode WHEN N'SIZE_CM' THEN N'SIZE_MM' WHEN N'LENGTH_M' THEN N'LENGTH_MM' ELSE a.AttributeCode END,
     av.ValueText,CONVERT(decimal(18,6),av.ValueNumber*CASE a.AttributeCode WHEN N'SIZE_CM' THEN 10 WHEN N'LENGTH_M' THEN 1000 ELSE 1 END)
    FROM prd.ProductAttributeValue av JOIN prd.ProductAttribute a ON a.Id=av.ProductAttributeId WHERE av.ProductSkuId=sk.Id AND av.ProductId=@ProductId
    EXCEPT SELECT d.AttributeCode,d.ValueText,d.ValueNumber FROM #Desired d WHERE d.PlanId=@PlanId);
  IF (SELECT COUNT(*) FROM #Match)>1 THROW 51663,N'Multiple equivalent SKU identities. No automatic merge or duplicate creation.',1;
  SET @TargetSkuId=NULL;SELECT @TargetSkuId=Id FROM #Match;
  IF @TargetSkuId IS NULL AND @Done=1 THROW 51663,N'Correction was previously recorded but desired SKU is missing.',1;
  IF @TargetSkuId IS NULL AND @OldSkuId IS NOT NULL
  BEGIN
   -- Complete original attribute guard before correcting an existing unposted SKU in place.
   IF NOT EXISTS(SELECT 1 FROM prd.ProductSku WHERE Id=@OldSkuId AND ProductId=@ProductId AND BaseUnitId=@UnitId AND IsActive=1)
    OR EXISTS(SELECT a.AttributeCode,av.ValueText,av.ValueNumber FROM prd.ProductAttributeValue av JOIN prd.ProductAttribute a ON a.Id=av.ProductAttributeId WHERE av.ProductSkuId=@OldSkuId
     EXCEPT SELECT AttributeCode,ValueText,ValueNumber FROM #OldAttribute WHERE PlanId=@PlanId)
    OR EXISTS(SELECT AttributeCode,ValueText,ValueNumber FROM #OldAttribute WHERE PlanId=@PlanId
     EXCEPT SELECT a.AttributeCode,av.ValueText,av.ValueNumber FROM prd.ProductAttributeValue av JOIN prd.ProductAttribute a ON a.Id=av.ProductAttributeId WHERE av.ProductSkuId=@OldSkuId)
    THROW 51663,N'Original SKU identity no longer matches supplied DB truth.',1;
   SET @TargetSkuId=@OldSkuId;
  END;
  SELECT @ProductCode=ProductCode,@ProductName=ProductName FROM prd.Product WHERE Id=@ProductId;
  SELECT @Display=STRING_AGG(CONVERT(nvarchar(max),a.AttributeName+N'='+COALESCE(d.ValueText,FORMAT(d.ValueNumber,N'0.######',N'en-US'))
   +CASE WHEN u.Id IS NULL THEN N'' ELSE N' '+COALESCE(u.DisplaySymbol,u.UnitName) END),N' / ') WITHIN GROUP(ORDER BY a.SortOrder,a.AttributeCode)
  FROM #Desired d JOIN prd.ProductAttribute a ON a.AttributeCode=d.AttributeCode LEFT JOIN cmn.Unit u ON u.Id=a.UnitId WHERE d.PlanId=@PlanId;
  SET @Display=@ProductName+CASE WHEN @Display IS NULL THEN N'' ELSE N' / '+@Display END;
  IF LEN(@Display)>200 THROW 51663,N'Corrected SKU name exceeds 200 characters.',1;
  IF @TargetSkuId IS NULL
  BEGIN
   -- Only the newly resolved 4-inch PVC 45-degree elbow needs a SKU if no exact identity exists.
   SET @Default=CASE WHEN EXISTS(SELECT 1 FROM prd.ProductSku WHERE ProductId=@ProductId AND IsDefault=1) THEN 0 ELSE 1 END;
   IF @Default=1 AND NOT EXISTS(SELECT 1 FROM prd.ProductSku WHERE SkuCode=@ProductCode) SET @SkuCode=@ProductCode;
   ELSE
   BEGIN
    SELECT @Next=ISNULL(MAX(TRY_CONVERT(int,SUBSTRING(SkuCode,LEN(@ProductCode)+2,80))),0)+1 FROM prd.ProductSku WITH(UPDLOCK,HOLDLOCK)
    WHERE LEFT(SkuCode,LEN(@ProductCode)+1)=@ProductCode+N'-';
    SET @SkuCode=@ProductCode+N'-'+CASE WHEN @Next<100000 THEN RIGHT(N'00000'+CONVERT(nvarchar(12),@Next),5) ELSE CONVERT(nvarchar(12),@Next) END;
   END;
   IF EXISTS(SELECT 1 FROM prd.ProductSku WHERE SkuCode=@SkuCode) THROW 51663,N'Generated SKU code collides.',1;
   INSERT prd.ProductSku(ProductId,SkuCode,SkuName,BaseUnitId,IsDefault,IsActive,CreatedAt) VALUES(@ProductId,@SkuCode,@Display,@UnitId,@Default,1,@Now);
   SET @TargetSkuId=CONVERT(int,SCOPE_IDENTITY());
  END;
  IF NOT EXISTS(SELECT 1 FROM prd.ProductSku WHERE Id=@TargetSkuId AND IsActive=1) THROW 51663,N'Exact matching SKU is inactive.',1;
  SET @NeedsChange=0;
  IF EXISTS(SELECT d.AttributeCode,d.ValueText,d.ValueNumber FROM #Desired d WHERE d.PlanId=@PlanId
    EXCEPT SELECT a.AttributeCode,av.ValueText,av.ValueNumber FROM prd.ProductAttributeValue av JOIN prd.ProductAttribute a ON a.Id=av.ProductAttributeId WHERE av.ProductSkuId=@TargetSkuId)
   OR EXISTS(SELECT a.AttributeCode,av.ValueText,av.ValueNumber FROM prd.ProductAttributeValue av JOIN prd.ProductAttribute a ON a.Id=av.ProductAttributeId WHERE av.ProductSkuId=@TargetSkuId
    EXCEPT SELECT d.AttributeCode,d.ValueText,d.ValueNumber FROM #Desired d WHERE d.PlanId=@PlanId)
   OR EXISTS(SELECT 1 FROM prd.ProductSku WHERE Id=@TargetSkuId AND ISNULL(SkuName,N'')<>@Display) SET @NeedsChange=1;
  IF @Done=1 AND @NeedsChange=1 THROW 51663,N'Corrected SKU changed since completion; do not overwrite.',1;
  IF @NeedsChange=1
  BEGIN
   IF EXISTS(SELECT 1 FROM inv.OpeningBalanceItem WHERE ProductSkuId=@TargetSkuId AND OpeningBalanceBatchId<>@BatchId)
    OR EXISTS(SELECT 1 FROM inv.InventoryLot WHERE ProductSkuId=@TargetSkuId)
    OR EXISTS(SELECT 1 FROM inv.InventoryTransaction WHERE ProductSkuId=@TargetSkuId)
    OR EXISTS(SELECT 1 FROM inv.InventoryBalance WHERE ProductSkuId=@TargetSkuId)
    THROW 51663,N'SKU correction would affect another workflow or formal stock. Stop.',1;
   IF EXISTS(SELECT 1 FROM prd.ProductAttributeValue WHERE ProductSkuId=@TargetSkuId AND (ProductId<>@ProductId OR ValueBoolean IS NOT NULL OR ValueDate IS NOT NULL))
    THROW 51663,N'Unexpected attribute owner/type.',1;
   IF EXISTS(SELECT ProductAttributeId FROM prd.ProductAttributeValue WHERE ProductSkuId=@TargetSkuId GROUP BY ProductAttributeId HAVING COUNT(*)>1)
    THROW 51663,N'Ambiguous duplicate attribute rows.',1;
   -- Preserve attribute Id while replacing its unit-specific definition and numeric value.
   UPDATE av SET ProductAttributeId=na.Id,ValueText=d.ValueText,ValueNumber=d.ValueNumber
   FROM prd.ProductAttributeValue av JOIN prd.ProductAttribute a ON a.Id=av.ProductAttributeId
   JOIN #Desired d ON d.PlanId=@PlanId AND d.AttributeCode=CASE a.AttributeCode WHEN N'SIZE_CM' THEN N'SIZE_MM' WHEN N'LENGTH_M' THEN N'LENGTH_MM' ELSE a.AttributeCode END
   JOIN prd.ProductAttribute na ON na.AttributeCode=d.AttributeCode WHERE av.ProductSkuId=@TargetSkuId;
   -- Only obsolete attributes on this uniquely guarded SKU; never delete Products/SKUs/items.
   DELETE av FROM prd.ProductAttributeValue av JOIN prd.ProductAttribute a ON a.Id=av.ProductAttributeId
   WHERE av.ProductSkuId=@TargetSkuId AND NOT EXISTS(SELECT 1 FROM #Desired d WHERE d.PlanId=@PlanId AND d.AttributeCode=a.AttributeCode);
   INSERT prd.ProductAttributeValue(ProductId,ProductSkuId,ProductAttributeId,ValueText,ValueNumber)
   SELECT @ProductId,@TargetSkuId,a.Id,d.ValueText,d.ValueNumber FROM #Desired d JOIN prd.ProductAttribute a ON a.AttributeCode=d.AttributeCode
   WHERE d.PlanId=@PlanId AND NOT EXISTS(SELECT 1 FROM prd.ProductAttributeValue av WHERE av.ProductSkuId=@TargetSkuId AND av.ProductAttributeId=a.Id);
   UPDATE prd.ProductSku SET SkuName=@Display,UpdatedAt=@Now WHERE Id=@TargetSkuId;
  END;
  IF @Done=0
  BEGIN
   UPDATE i SET ProductSkuId=@TargetSkuId,UpdatedAt=@Now,UpdatedBy=@Actor FROM inv.OpeningBalanceItem i JOIN #Manifest m ON m.ItemId=i.Id
   JOIN #PlanSource ps ON ps.SourceNo=m.SourceNo AND ps.PlanId=@PlanId WHERE i.OpeningBalanceBatchId=@BatchId AND ISNULL(i.ProductSkuId,0)<>@TargetSkuId;
   INSERT prd.CategoryAttribute(ProductCategoryId,ProductAttributeId,IsRequired,IsSkuAttribute,SortOrder)
   SELECT DISTINCT p.ProductCategoryId,a.Id,0,1,a.SortOrder FROM prd.Product p CROSS JOIN #Desired d JOIN prd.ProductAttribute a ON a.AttributeCode=d.AttributeCode
   WHERE p.Id=@ProductId AND d.PlanId=@PlanId AND NOT EXISTS(SELECT 1 FROM prd.CategoryAttribute ca WHERE ca.ProductCategoryId=p.ProductCategoryId AND ca.ProductAttributeId=a.Id);
  END;
  IF EXISTS(SELECT 1 FROM #PlanSource ps JOIN #Manifest m ON m.SourceNo=ps.SourceNo JOIN inv.OpeningBalanceItem i ON i.Id=m.ItemId
    WHERE ps.PlanId=@PlanId AND (i.ProductSkuId IS NULL OR i.ProductSkuId<>@TargetSkuId)) THROW 51663,N'Corrected item mapping verification failed.',1;
  INSERT #Resolved VALUES(@PlanId,@TargetSkuId);
  FETCH NEXT FROM plans INTO @PlanId,@OldSkuId,@ProductId,@UnitId;
 END;
 CLOSE plans;DEALLOCATE plans;
 IF @Done=0
 BEGIN
  -- Excluded is an existing item status; ValidationStatus has no Excluded enum (Valid/Warning/Blocking only).
  UPDATE i SET Status=N'Excluded',ValidationStatus=N'Valid',ValidationMessage=N'06版已定案排除：不計入資產／本次期初庫存，不參與正式入庫。',UpdatedAt=@Now,UpdatedBy=@Actor
  FROM inv.OpeningBalanceItem i JOIN #Manifest m ON m.ItemId=i.Id WHERE i.OpeningBalanceBatchId=@BatchId AND m.SourceNo IN(139,140,141,142);
  -- Only resolved PendingReview rows return to Draft. This is NOT human confirmation or batch preparation.
  -- Clear obsolete Blocking by marking "not yet checked" as Warning; only CheckBatchAsync supplies authoritative validation.
  UPDATE i SET Status=N'Draft',ValidationStatus=N'Warning',ValidationMessage=N'06版資料已定案；尚待執行正式批次檢查。',UpdatedAt=@Now,UpdatedBy=@Actor
  FROM inv.OpeningBalanceItem i JOIN #Manifest m ON m.ItemId=i.Id WHERE i.OpeningBalanceBatchId=@BatchId
   AND m.SourceNo IN(26,44,50,62,136,166,186,198) AND i.Status=N'PendingReview';
 END;
 -- Final assertions are correction postconditions, not a substitute for Application Service Validation.
 IF (SELECT COUNT(*) FROM inv.OpeningBalanceItem WHERE OpeningBalanceBatchId=@BatchId)<>201
  OR (SELECT COUNT(*) FROM inv.OpeningBalanceItem WHERE OpeningBalanceBatchId=@BatchId AND Status=N'Excluded')<>4
  OR (SELECT COUNT(*) FROM inv.OpeningBalanceItem WHERE OpeningBalanceBatchId=@BatchId AND Status<>N'Excluded')<>197
  OR EXISTS(SELECT 1 FROM inv.OpeningBalanceItem WHERE OpeningBalanceBatchId=@BatchId AND (Status=N'PendingReview' OR ValidationStatus=N'Blocking'))
  OR EXISTS(SELECT 1 FROM inv.OpeningBalanceItem WHERE OpeningBalanceBatchId=@BatchId AND Status<>N'Excluded' AND ProductSkuId IS NULL)
  THROW 51663,N'201 / 4 Excluded / 197 Included / no pending/blocking correction assertion failed.',1;
 IF EXISTS(SELECT 1 FROM #Manifest m JOIN inv.OpeningBalanceItem i ON i.Id=m.ItemId
  WHERE (m.SourceNo IN(139,140,141,142) AND i.Status<>N'Excluded') OR (m.SourceNo NOT IN(139,140,141,142) AND i.Status=N'Excluded'))
  THROW 51663,N'Wrong source items excluded.',1;
 IF EXISTS(SELECT 1 FROM inv.OpeningBalanceItem i JOIN prd.ProductSku sk ON sk.Id=i.ProductSkuId
  JOIN prd.ProductAttributeValue av ON av.ProductSkuId=sk.Id JOIN prd.ProductAttribute a ON a.Id=av.ProductAttributeId
  WHERE i.OpeningBalanceBatchId=@BatchId AND i.Status<>N'Excluded' AND a.AttributeCode IN(N'SIZE_CM',N'LENGTH_M'))
  THROW 51663,N'Unnormalized metric length remains.',1;
 IF EXISTS(SELECT 1 FROM #Manifest m JOIN inv.OpeningBalanceItem i ON i.Id=m.ItemId JOIN prd.ProductAttributeValue av ON av.ProductSkuId=i.ProductSkuId
  JOIN prd.ProductAttribute a ON a.Id=av.ProductAttributeId WHERE m.SourceNo IN(61,62,63) AND a.AttributeCode=N'COLOR'
  AND (av.ValueText IS NOT NULL OR av.ValueNumber IS NOT NULL OR av.ValueBoolean IS NOT NULL OR av.ValueDate IS NOT NULL))
  THROW 51663,N'Unconfirmed color must remain NULL.',1;
 IF @Done=0
 BEGIN
  SELECT @NewJson=(SELECT
   JSON_QUERY((SELECT * FROM inv.OpeningBalanceItem WHERE OpeningBalanceBatchId=@BatchId ORDER BY Id FOR JSON PATH,INCLUDE_NULL_VALUES)) AS Items,
   JSON_QUERY((SELECT * FROM prd.Product WHERE Id IN(SELECT ProductId FROM #Plan) ORDER BY Id FOR JSON PATH,INCLUDE_NULL_VALUES)) AS Products,
   JSON_QUERY((SELECT * FROM prd.ProductSku WHERE ProductId IN(SELECT ProductId FROM #Plan) ORDER BY Id FOR JSON PATH,INCLUDE_NULL_VALUES)) AS Skus,
   JSON_QUERY((SELECT * FROM prd.ProductAttributeValue WHERE ProductId IN(SELECT ProductId FROM #Plan) ORDER BY Id FOR JSON PATH,INCLUDE_NULL_VALUES)) AS Attributes,
   JSON_QUERY((SELECT * FROM prd.ProductAttribute ORDER BY Id FOR JSON PATH,INCLUDE_NULL_VALUES)) AS AttributeDefinitions,
   JSON_QUERY((SELECT * FROM prd.ProductAlias WHERE ProductId=7 ORDER BY Id FOR JSON PATH,INCLUDE_NULL_VALUES)) AS EngineeringAliases,
   JSON_QUERY((SELECT * FROM prd.CategoryAttribute WHERE ProductCategoryId IN(SELECT p.ProductCategoryId FROM prd.Product p JOIN #Plan sp ON sp.ProductId=p.Id)
    ORDER BY ProductCategoryId,ProductAttributeId FOR JSON PATH,INCLUDE_NULL_VALUES)) AS CategoryAttributes
   FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
  INSERT log.AuditLog(Action,TargetType,TargetId,TargetCode,ActorUserName,OccurredAt,Summary,OldValuesJson,NewValuesJson,Remark)
  VALUES(N'DataCorrection',N'OpeningBalanceBatch',CONVERT(nvarchar(100),@BatchId),@BatchCode,@Actor,@Now,N'660 R07 correction completed',@OldJson,@NewJson,
   N'06 Excel (3) + 2026-10-29 user decisions; no confirmation/posting. SourceDescription/quantity/Ids retained.');
 END;
 COMMIT;
 SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
 SELECT @BatchId AS BatchId,@BatchCode AS BatchCode,CASE WHEN @Done=1 THEN N'Already corrected; verified and skipped' ELSE N'Corrected only; run Check -> Prepare -> Post via existing Service' END AS Result;
 SELECT Status,ValidationStatus,COUNT(*) AS ItemCount FROM inv.OpeningBalanceItem WHERE OpeningBalanceBatchId=@BatchId GROUP BY Status,ValidationStatus;
 SELECT m.SourceNo,i.Id,i.Status,i.ValidationStatus,sk.SkuCode,sk.SkuName,m.LocationCode,m.BinCode,i.AvailableQuantity
 FROM #Manifest m JOIN inv.OpeningBalanceItem i ON i.Id=m.ItemId LEFT JOIN prd.ProductSku sk ON sk.Id=i.ProductSkuId
 WHERE EXISTS(SELECT 1 FROM #PlanSource ps WHERE ps.SourceNo=m.SourceNo) OR m.SourceNo IN(61,62,63,139,140,141,142) ORDER BY m.SourceNo;
END TRY
BEGIN CATCH
 IF CURSOR_STATUS('local','plans')>=0 CLOSE plans;
 IF CURSOR_STATUS('local','plans')>=-1 DEALLOCATE plans;
 IF @@TRANCOUNT>0 ROLLBACK;
 SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
 THROW;
END CATCH;
