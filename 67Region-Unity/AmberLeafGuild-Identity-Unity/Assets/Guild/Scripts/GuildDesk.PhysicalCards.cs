using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private enum CardPlace { Away, Table, Hand, Delivery }
        private GuildIdentityModel identity;
        private GuildCardGrip cardGrip;
        private GuildRegisterCardView registerCardView;
        private float registerLift;
        private CardPlace cardPlace;
        private bool cardMatched, cardBack, atSupply, cardDragging;
        private int cardMouseId;
        private float cardScale, cardAngle, cardTime;
        private Vector2 dragOffset, draggedViewport;
        private Vector3 tablePosition, flightStart;
        private Quaternion flightRotation;

        private bool CardService => cardPlace != CardPlace.Away &&
            (panel == Panel.Enrollment || panel == Panel.Registry || panel == Panel.CardInspection);
        private bool EnrollmentAtCounter => panel == Panel.Enrollment && writingPurpose == CardPurpose.Enrollment;
        private bool FreeCardView => EnrollmentAtCounter || panel == Panel.CardInspection ||
            panel == Panel.Enrollment && cardPlace is (CardPlace.Hand or CardPlace.Delivery);
        private bool PointedRegister => PointedStation(out _)?.station == GuildStation.Kind.Registry;
        private bool PointedEnrollmentCard => cardPlace == CardPlace.Table && CardUnderPointer(new Vector2(.5f,.5f));
        private bool PointedEnrollmentRecipient => CanDeliver && AtCounter && LookingAtActor(visitors[activeVisitor].actor);
        private bool CardOnCounter => AtCounter && heldToken.HasValue && cardPlace == CardPlace.Table && !CardService;
        private bool CanDeliver => cardPlace == CardPlace.Hand && (panel == Panel.Enrollment
            ? !string.IsNullOrWhiteSpace(inscription) : cardMatched);
        private Vector3 CounterSpot => guestSpot.position + new Vector3(-.47f, 1.241f, 1.82f);
        private Vector3 OwnerHand => visitors[activeVisitor].actor.CardHandoffPoint;

        private void OpenPhysicalCard(GuildToken token, bool supply)
        {
            HideCards();
            if (!identity)
            {
                identity = GuildIdentityModel.Create(regularFont,titleFont);
                identity.gameObject.AddComponent<GuildStation>().station = GuildStation.Kind.PresentedCard;
            }
            identity.gameObject.SetActive(true);
            Visitor holder = visitors[activeVisitor];
            identity.SetHolder(holder, autographs.Print(holder.actor.Profile.name));
            identity.Print(token.rank,token.number,token.name,IsFang(holder));
            atSupply=supply;
            cardBack=cardMatched=cardDragging=false;
            cardAngle=0;
            cardScale=1;
            cardTime=0;
            cardPlace=CardPlace.Table;
            // The pad and book are serialized scene references shared by existing halls.
            tablePosition=supply && !EnrollmentAtCounter ? registryPoint.parent.TransformPoint(new Vector3(-.17f,1.124f,.339f)) : CounterSpot;
            flightStart=supply ? tablePosition : OwnerHand;
            flightRotation=supply ? TableRotation : Quaternion.Euler(38,170,-12);
            identity.transform.SetPositionAndRotation(flightStart,flightRotation);
            registerLift=0;
            identity.gameObject.SetActive(supply || CardOnCounter);
        }

        private Quaternion TableRotation => Quaternion.Euler(90,atSupply && !EnrollmentAtCounter ? 251 : 172,0);

        private void ReturnPresentedCardToDesk()
        {
            registerCardView?.Hide();
            registerLift=0;
            if (cardPlace == CardPlace.Hand) PlayCardHandle();
            cardPlace=CardPlace.Table;
            cardDragging=false;
            cardTime=.46f;
            identity.transform.SetPositionAndRotation(tablePosition,TableRotation);
            identity.gameObject.SetActive(true);
        }

        private void PoseCardOnDesk()
        {
            Transform card=identity.transform;
            Quaternion target = TableRotation;
            if (atSupply || cardTime >= .46f)
            {
                if (card.position != tablePosition || card.rotation != target)
                    card.SetPositionAndRotation(tablePosition, target);
                return;
            }
            float t = Mathf.SmoothStep(0, 1, cardTime / .46f);
            card.SetPositionAndRotation(Vector3.Lerp(flightStart, tablePosition, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * .055f),
                Quaternion.Slerp(flightRotation, target, t));
        }

        private void PutCardDown() => PlaceOnCounter(CounterSpot);

        private void PlaceOnCounter(Vector3 spot)
        {
            if (cardPlace!=CardPlace.Hand) return;
            cardDragging=false;
            if(panel!=Panel.Registry) cardBack=false;
            atSupply=false;
            tablePosition=spot;
            flightStart=identity.transform.position;
            flightRotation=identity.transform.rotation;
            cardTime=0;
            cardPlace=CardPlace.Table;
            if (panel == Panel.Enrollment && !EnrollmentAtCounter) CaptureLook(false);
            PlayCardHandle();
        }

        private void PickUpCard()
        {
            if(cardPlace!=CardPlace.Table) return;
            identity.gameObject.SetActive(true);
            cardPlace=CardPlace.Hand;
            PlayCardHandle();
            cardTime=0;
            if (panel == Panel.Registry && heldToken.HasValue) learnedCardRegister = true;
            if (panel == Panel.Enrollment && !EnrollmentAtCounter)
            {
                KeepCameraHeading();
                CaptureLook(Application.isFocused && !ControlMenuOpen);
            }
            if(panel!=Panel.Registry)
            {
                cardBack=false;
                cardAngle=0;
                cardScale=1;
            }
        }

        private void InspectPresentedCard()
        {
            if (!CardOnCounter) return;
            if (panel == Panel.Visitor) KeepCameraHeading();
            PickUpCard();
            SetPanel(Panel.CardInspection);
        }

        private void FlipHeldCard()
        {
            if (cardPlace != CardPlace.Hand) return;
            cardBack = !cardBack;
            PlayCardHandle();
        }

        private void StartDelivery()
        {
            if(!CanDeliver || !AtCounter) return;
            cardDragging=false;
            cardPlace=CardPlace.Delivery;
            PlayCardHandle();
            flightStart=identity.transform.position;
            flightRotation=identity.transform.rotation;
            cardTime=0;
        }

        private void FinishDelivery()
        {
            if (cardPlace!=CardPlace.Delivery) return;
            if (panel==Panel.Enrollment) CommitIssuedCard();
            else if(panel==Panel.Registry && cardMatched && heldToken.HasValue)
            {
                tokenVerified=true;
                heldToken=null;
                bookFeedback=null;
                LeaveRegister();
            }
        }

        private void StopPhysicalCard()
        {
            registerCardView?.Hide();
            registerLift=0;
            cardPlace=CardPlace.Away;
            cardDragging=false;
            cardMatched=false;
            if(identity!=null) identity.gameObject.SetActive(false);
        }

        private void UpdateCardKeys()
        {
            if(cardPlace==CardPlace.Delivery) return;
            if (FreeCardView)
            {
                if (!Application.isFocused) return;
                UpdateLook(Time.deltaTime, new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")));
                if (cardPlace == CardPlace.Hand)
                {
                    if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Tab)) FlipHeldCard();
                    cardScale = Mathf.Clamp(cardScale + Input.mouseScrollDelta.y * .06f, .75f, 1.22f);
                }
                if (panel == Panel.CardInspection && (Input.GetKeyDown(KeyCode.R) ||
                    Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
                    TurnToRegister(Panel.Registry);
                else if (panel == Panel.Enrollment && Input.GetKeyDown(KeyCode.Delete)) RefuseIntake();
                else if (Input.GetKeyDown(KeyCode.Home))
                {
                    if (panel == Panel.CardInspection) SetPanel(Panel.None);
                    else PutCardDown();
                }
                else if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.E) ||
                    Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                    Interact(Input.GetMouseButtonDown(0));
                return;
            }
            if(panel==Panel.Registry && !cardMatched) RegistryPageKeys();
            if (Input.GetKeyDown(KeyCode.Tab)) FlipHeldCard();
            if(Input.GetKeyDown(KeyCode.Home)) PutCardDown();
            if(Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                if(cardPlace==CardPlace.Table) PickUpCard();
                else if(panel==Panel.Registry && !cardMatched && (CheckingFangCard || CurrentRegisterPage!=null)) CheckToken(CurrentRegisterPage);
                else StartDelivery();
            }
        }

        private void UseEnrollmentCard()
        {
            if (PointedEnrollmentCard) PickUpCard();
            else if (PointedEnrollmentRecipient) StartDelivery();
        }

        private void ToggleRegisterCard()
        {
            if(panel!=Panel.Registry || !heldToken.HasValue) return;
            if(cardPlace==CardPlace.Hand) PutCardDown();
            else if(cardPlace==CardPlace.Table) PickUpCard();
        }

        private void PosePhysicalCard(float dt)
        {
            cardTime+=dt;
            bool onTable=cardPlace==CardPlace.Table;
            bool readingBook=panel==Panel.Registry && cardPlace!=CardPlace.Delivery;
            float tan=Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f);
            if (!FreeCardView) AimAtPhysicalCard(dt,tan,onTable,readingBook);
            Transform card=identity.transform;
            if(readingBook)
            {
                registerLift=Mathf.MoveTowards(registerLift,onTable ? 0 : 1,dt/.23f);
                if(registerLift<=0)
                {
                    identity.gameObject.SetActive(false);
                    registerCardView?.Hide();
                    return;
                }
                registerCardView ??= new GuildRegisterCardView(view);
                registerCardView.Show();
            }
            else registerCardView?.Hide();
            if(onTable && !readingBook)
            {
                PoseCardOnDesk();
                return;
            }
            if(cardPlace==CardPlace.Delivery)
            {
                float t=Mathf.SmoothStep(0,1,cardTime/.66f);
                card.position=Vector3.Lerp(flightStart,OwnerHand,t)+Vector3.up*(.12f*Mathf.Sin(t*Mathf.PI));
                card.rotation=Quaternion.Slerp(flightRotation,Quaternion.Euler(68,171,5),t);
                if(t>=1) FinishDelivery();
                return;
            }
            Vector2 uv=cardDragging ? draggedViewport : new Vector2(.748f,.51f);
            float logicalWidth=Mathf.Max(1440f,Screen.width/Mathf.Min(Screen.width/1440f,Screen.height/810f));
            if(readingBook)
            {
                if(!cardDragging) uv.x=.5f+(registerSpreadOpen ? 245f : 310f)/logicalWidth;
                uv.y=Mathf.Lerp(-.38f,uv.y,Mathf.SmoothStep(0,1,registerLift));
            }
            // Cap width independently of aspect so the card stays beside the register on a tall screen.
            float targetWidth=Mathf.Min((readingBook ? 467f : 530f)*cardScale,logicalWidth*.435f);
            float depth=GuildIdentityModel.CardWidth/(2*tan*view.aspect*(targetWidth/logicalWidth));
            Vector3 hand=view.ViewportToWorldPoint(new Vector3(uv.x,uv.y,depth));
            cardAngle=Mathf.MoveTowards(cardAngle,cardBack ? 180 : 0,dt*490);
            Quaternion tilt=view.transform.rotation*Quaternion.Euler(-3,cardAngle-4,-3);
            card.position=readingBook ? hand : Vector3.Lerp(card.position,hand,1-Mathf.Exp(-dt*(cardDragging?34:17)));
            card.rotation=readingBook ? tilt : Quaternion.Slerp(card.rotation,tilt,1-Mathf.Exp(-dt*22));
        }

        private void AimAtPhysicalCard(float dt,float tan,bool onTable,bool readingBook)
        {
            GuildActor owner = visitors[activeVisitor].actor;
            Vector3 target = readingBook ? registryPoint.position : onTable ? tablePosition :
                owner.Slime ? owner.FaceTarget : OwnerHand;
            Vector2 focus=readingBook ? new Vector2(.49f,.35f) : onTable ? new Vector2(.70f,.51f) : new Vector2(.53f,.60f);
            var sight=new Vector3((focus.x-.5f)*2*tan*view.aspect,(focus.y-.5f)*2*tan,1).normalized;
            Quaternion aim=Quaternion.LookRotation(target-view.transform.position,Vector3.up)
                *Quaternion.Inverse(Quaternion.LookRotation(sight,Vector3.up));
            float approach=1-Mathf.Exp(-dt*13);
            view.transform.rotation=Quaternion.Slerp(view.transform.rotation,aim,approach);
            // Resume the ordinary first-person look from the pose actually used at this workstation.
            displayLook = CameraHeading();
        }

        private void KeepCameraHeading() => look = displayLook = CameraHeading();

        private Vector2 CameraHeading()
        {
            Vector3 localEuler=view.transform.localRotation.eulerAngles;
            return new Vector2(Mathf.DeltaAngle(forwardView.eulerAngles.y,localEuler.y),
                Mathf.DeltaAngle(forwardView.eulerAngles.x,localEuler.x));
        }

        private Vector2 PointerViewport(Vector2 p) => new Vector2(p.x*uiScale/Screen.width,1-p.y*uiScale/Screen.height);
        private bool CardUnderPointer(Vector2 uv)
        {
            if(identity==null || !identity.gameObject.activeSelf) return false;
            identity.SyncForPicking();
            return Physics.Raycast(view.ViewportPointToRay(uv),out var hit,5,1<<GuildIdentityModel.HitLayer,QueryTriggerInteraction.Collide)
                && hit.collider.gameObject==identity.gameObject;
        }

        private bool FindPlaceOnCounter(Vector2 pointer, out Vector3 spot)
        {
            var plane = new Plane(Vector3.up,CounterSpot);
            var ray = view.ViewportPointToRay(pointer);
            spot = CounterSpot;
            if (!plane.Raycast(ray,out float travel) || travel > 3f) return false;
            Vector3 hit = ray.GetPoint(travel);
            // Use the clear lip along the player side of the counter, away from the book and bell.
            if (Mathf.Abs(hit.x-CounterSpot.x) > 2.1f || Mathf.Abs(hit.z-CounterSpot.z) > .30f) return false;
            spot.x = Mathf.Clamp(hit.x,guestSpot.position.x-1.54f,guestSpot.position.x+1.54f);
            spot.z = Mathf.Clamp(hit.z, CounterSpot.z+.006f, CounterSpot.z+.078f);
            return true;
        }

        private Rect DeliveryTarget(float width,float height)
        {
            Vector3 uv=view.WorldToViewportPoint(OwnerHand);
            return new Rect(uv.x*width-89,(1-uv.y)*height-36,178,72);
        }

        private void CardPointer(float width,float height,Rect controls)
        {
            Event e=Event.current;
            int id=GUIUtility.GetControlID(0x671be,FocusType.Passive);
            Vector2 uv=PointerViewport(paperPointer);
            if(cardPlace==CardPlace.Delivery) return;
            bool checking=panel==Panel.Registry;
            if (checking && e.type==EventType.MouseDown && e.button==0)
            {
                Rect book=RegisterBookBounds(width,height,true);
                Rect first=RegisterTab(book,GuildRank.S,true);
                Rect last=RegisterTab(book,GuildRank.F,true);
                if (Rect.MinMaxRect(first.xMin,first.yMin,first.xMax,last.yMax).Contains(paperPointer)
                    || (registerSpreadOpen && (RegisterPageButtonBounds(book,-1).Contains(paperPointer)
                        || RegisterPageButtonBounds(book,1).Contains(paperPointer)))) return;
            }
            if(checking && e.type==EventType.MouseDown && e.button==1)
            {
                if (cardPlace == CardPlace.Hand && CardUnderPointer(uv)) FlipHeldCard();
                else ToggleRegisterCard();
                ReleaseCardCapture();
                e.Use();
                return;
            }
            if(checking && ((e.type==EventType.MouseUp && e.button==1) || e.type==EventType.ContextClick))
            {
                e.Use();
                return;
            }
            bool rightOfPanel=!controls.Contains(paperPointer) && paperPointer.y<height-72;
            bool canTouch=checking ? !controls.Contains(paperPointer) && cardPlace==CardPlace.Hand : rightOfPanel;
            if(e.type==EventType.ScrollWheel && cardPlace==CardPlace.Hand && canTouch && (!checking || CardUnderPointer(uv)))
            {
                cardScale=Mathf.Clamp(cardScale-e.delta.y*.06f,.75f,1.22f);
                e.Use(); return;
            }
            if(e.rawType==EventType.MouseUp && e.button==0 && cardDragging)
            {
                cardDragging=false;
                GUIUtility.hotControl=0;
                cardMouseId=0;
                Rect target=checking ? RegisterActionRect(controls) : DeliveryTarget(width,height);
                if(CanDeliver && target.Contains(paperPointer)) StartDelivery();
                else if(rightOfPanel && (!checking || !RegisterBookBounds(width,height,true).Contains(paperPointer)) &&
                    FindPlaceOnCounter(uv,out Vector3 spot))
                {
                    PlaceOnCounter(spot);
                }
                e.Use(); return;
            }
            if(cardDragging && e.type==EventType.MouseDrag)
            {
                draggedViewport=new Vector2(Mathf.Clamp(uv.x+dragOffset.x,.31f,.91f),Mathf.Clamp(uv.y+dragOffset.y,.15f,.84f));
                e.Use(); return;
            }
            if(e.type!=EventType.MouseDown || !canTouch || !CardUnderPointer(uv)) return;
            if(e.button==1 && cardPlace==CardPlace.Hand) FlipHeldCard();
            else if(e.button==0)
            {
                if(cardPlace==CardPlace.Table) PickUpCard();
                else
                {
                    draggedViewport=view.WorldToViewportPoint(identity.transform.position);
                    dragOffset=draggedViewport-uv;
                    cardDragging=true;
                    GUIUtility.hotControl=cardMouseId=id;
                }
            }
            else return;
            e.Use();
        }

        private void DrawCardHand()
        {
            bool releasing=cardPlace==CardPlace.Delivery;
            bool overBook=panel==Panel.Registry && !releasing && registerLift>0;
            if(cardPlace!=CardPlace.Hand && !releasing && !overBook) return;
            Vector3 a=view.WorldToViewportPoint(identity.transform.TransformPoint(new Vector3(.435f,-.247f,0)));
            Vector3 b=view.WorldToViewportPoint(identity.transform.TransformPoint(new Vector3(-.435f,-.247f,0)));
            Vector3 grip=a.x>b.x ? a : b;
            float attach=overBook ? Mathf.SmoothStep(0,1,registerLift) : releasing ? 1-Mathf.SmoothStep(0,1,cardTime/.28f) : Mathf.SmoothStep(0,1,cardTime/.28f);
            if(attach<=0) return;
            float scale=Mathf.Min(Screen.width/1440f,Screen.height/810f);
            float width=Screen.width/scale, height=Screen.height/scale;
            float size=Mathf.Min(width*.235f,320f)*cardScale*(releasing ? Mathf.Lerp(.7f,1,attach) : 1);
            var topLeft=new Vector2(grip.x+((1-attach)*55-size*.035f)/width,
                grip.y-((1-attach)*64-size*.048f)/height);
            cardGrip ??= new GuildCardGrip(identity.GetComponent<BoxCollider>());
            cardGrip.ExtendSleeve(overBook ? Mathf.Max(0,topLeft.y*height/size-.86f) : 0);
            cardGrip.Draw(overBook ? registerCardView.camera : view,topLeft,size/height,attach);
        }

        private void ReleaseCardCapture()
        {
            if(cardDragging || cardMouseId==0) return;
            if(GUIUtility.hotControl==cardMouseId) GUIUtility.hotControl=0;
            cardMouseId=0;
        }
    }
}
