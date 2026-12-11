# Jake — yeni animasyon sürümleri ve uzak test alanı

## Sonuç

Animator'da kullanılan 18 farklı klibin tamamı Blender'da yeniden oluşturulan hareket sürümleriyle değiştirildi. Öğretmenin hareket eğrileri kopyalanmadı; iskelet ve model uyumluluğu için şablonun rest iskeleti kullanıldı. Önceki öğrenci Action'ları ve eski proje sürümü yedeklerde korunur.

## Animasyonlar ve kontroller

| Klip | Yeni hareket | Kontrol / durum |
|---|---|---|
| idle | Meraklı baş dönüşleri, asimetrik eller, nefes | Hareketsiz bekleme |
| attack_idle | Ağırlık değiştiren sıkı boks gardı | Saldırı sonrası bekleme |
| walk | Karşılıklı geniş kol salınımlı neşeli yürüyüş | WASD; Sol Ctrl ile yürüyüş modu |
| run | Öne eğilen, dirsekleri bükülü hızlı koşu | WASD; varsayılan koşu modu |
| jump | Çömelme hazırlığı, açılan kollar, toplanan dizler, yumuşak iniş | Space |
| dash | Kısa hazırlık, omuzla öne atılma, toparlanma | Sol Shift |
| attack_punch_01 | Gövde dönüşlü sağ kroşe / düz çapraz vuruş | Sol tık, 1. vuruş |
| attack_punch_02 | Yükselen sol aparkat | Kombo penceresinde ikinci sol tık |
| attack_kick | Kalça dönüşlü yana tekme | Sağ tık |
| crouch_idle | Alçak, dikkatli gard ve etrafa bakma | C ile eğilip bekleme |
| crouch_walk | Eller önde sessiz adımlar | C + WASD |
| victory | Çift yumrukla yukarı kutlama | 1 |
| taunt_victory | Baş üstünden el sallama ve eğilerek selam | 2 |
| climb | Karşılıklı üst tutuş ve çapraz diz kaldırma | Özgün merdivende E, W/S |
| climb_end | Kenara çekilme ve kontrollü adım | Merdivenin üstünden çıkış |
| swim_idle | Ellerle su çevirme, karşılıklı ayak hareketi | Suda hareketsiz bekleme |
| swim | Yatay kurbağalama ve çift ayak itişi | Suda WASD |
| death | Sendeleme, diz kırılması, yana düşme ve son pozu tutma | X |

Tüm klipler 24 FPS olarak Generic rig ile, import ölçeği 1.0 kullanılarak aktarılır. Idle, attack_idle, walk, run, crouch_idle, crouch_walk, climb, swim_idle ve swim döngülüdür. Diğer klipler tek sefer oynar. Root motion kapalıdır; dünya hareketini CharacterController yönetir. Dash ve taunt süreleri yeni kliplere göre ayarlanmıştır.

Kaynak gait döngülerinde basan ayak ileri yönün tersine gider. Retarget sırasında omuz, dirsek, bilek, kalça ve diz bağlantıları rest konumuna sabitlenir. Şablonda bağımsız kök olan ayak kemikleri, pozlanmış kaval kemiğinin ucuna hizalanır. Kaynak scale kanalları bake sırasında korunur.

## Uzak test alanı

Zemin merkezi (24,0,10), başlangıca kuş uçuşu yaklaşık 26 metre uzakta. (7,0,2) ile (19,0,8) arasında yürüyüş köprüsü vardır. Alan başlangıç meydanından ayrıdır ve yürüyerek erişilebilir.

- Eğilme tüneli: merkez x=21.5,z=11; tavan altı 1.3m.
- İki hitbox'lı manken: (25.5,0,12) ve (28,0,12). Hasar sayacı ve vuruş tepkisi korunur.
- Ek merdiven veya yükseltilmiş tırmanma platformu yoktur.
- Öğretmenin deniz fenerindeki özgün merdiveni yerinde kalır.
- Yeni malzemeler Assets/Art/Materials/PracticeArea altında URP Lit kullanır. Materyal bağlantısı ve shader desteği doğrulanmıştır.

C ile CharacterController.height=1.0, center.y=0.5 olur. Tavan altında ayağa kalkma engellenir. X ile ölüm sırasında kamera girdisi kapanır.

## Kontroller

Unity 6000.3.25f1 Windows Development Build: Succeeded, 0 hata, 0 uyarı.

- Animator'daki her hareketin Custom klasöründeki kliplere bağlı olduğu doğrulandı; öğretmenin aktif klibi kalmadı.
- 18 klip, öğretmenin aynı adlı bütün referanslarıyla örnek pozlar üzerinden karşılaştırıldı. Sadece dosya adı değişikliği yapılmadığı doğrulandı.
- 18 klibin her karesinde kol ve bacak eklem bağlantıları kontrol edildi.
- 9 döngünün başlangıç ve bitiş pozları karşılaştırıldı.
- Kaynak gait yönü, sonlu dönüşümler, bake edilmiş scale kanalları ve animasyon sıçramaları kontrol edildi.
- Eğilme/tavan, manken sayaçları, özgün merdiven bağlantısı ve ölümde kamera girdisi kontrolleri geçti.
- Yürüyüş köprüsü boyunca 21 noktada zemin teması doğrulandı.
- Yeni alan ve her klibin CPU ile bake edilmiş örnek mesh pozu render edilerek incelendi.

Tam bir elle oynanış turu yapılmadı. Doğrulama, açık editörün proje kilidine dokunmadan ayrı kopyada yapıldı ve doğrulanan dosyalar ana projeye aktarıldı.

## Dosyalar

- Backups/Jake_All_Custom_Variants.blend: 18 V2_ kaynak Action, 18 EXPORT_ hedef Action ve önceki 8 öğrenci Action'ı. İçe aktarılmış öğretmen animasyon take'leri bu dosyadan temizlendi.
- Backups/Unused_Blender_Files.zip: önceki 7 Blender dosyasının arşivi; özgün dosya, ara kaynak, eski retarget sürümleri ve kaydedilmemiş çalışma yedeğini içerir. ZIP içindeki dosyalar silinmeden önce SHA-256 ile doğrulandı.
- Assets/Animations/Custom/: 18 FBX.
- Assets/Art/Character/Jake/Models/AC_ThirdPerson.controller: yeni bağlantılar.
- Builds/Windows/JakeFinal.exe: güncel çalıştırılabilir; yanındaki veri dosyalarıyla birlikte kullanılır.
- Backups/BeforeAllVariants/: bu değişiklikten önceki sahne, controller, script ve animasyon yedeği.
- Tools/variants_manifest.json: hareket tanımları, kare sayıları ve loop bilgisi.
- Tools/behaviour_checks.txt ve Tools/blender_variants_checks.json: teknik kontroller.
- Tools/practice_area.png ve Tools/pose_*.png: kontrol renderları.
- Tools/author_variants.py ve Tools/retarget_variants.py: hareket üretimi ve aktarım scriptleri.

## Blender dosyası temizliği

Proje klasöründe yalnızca güncel Backups/Jake_All_Custom_Variants.blend bırakıldı. 7 eski/ara .blend ve .blend1 dosyası, klasör yolları korunarak Backups/Unused_Blender_Files.zip içine yedeklendi ve açık dosyalar olarak kaldırıldı. Assets içindeki 18 FBX ve Animator bağlantıları değiştirilmedi. Üretimi baştan çalıştırmak gerektiğinde özgün Blender kaynağı ZIP içinden geri çıkarılabilir; ara kaynak dosyasını author_variants.py yeniden üretir.
