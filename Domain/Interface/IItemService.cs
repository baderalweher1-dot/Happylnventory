using Domain.DTO.Item;
using Domain.DTO.Warehous;
using SharedKernel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.Interface
{
    public interface IItemService
    {
        Task<DataTable<ItemList>> GetItemsDataTable(ItemFilter param);
        Task<OperationResult> CreateItems(ItemForm form);
        Task<OperationResult<ItemForm>> GetItemDetails(Guid Id);
        Task<ItemFormData> GetItemsFormData();
        Task<OperationResult> UpdateItem(ItemForm form);
        Task<OperationResult> DeleteItem(Guid id);
    }
}
