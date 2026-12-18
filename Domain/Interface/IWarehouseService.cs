using Domain.DTO.Item;
using Domain.DTO.Warehous;
using DTO;
using SharedKernel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.Interface
{
    public interface IWarehouseService
    {
        Task<OperationResult<WarehousForm>> CreateWarehous(WarehousForm form);
        Task<OperationResult<WarehousForm>> UpdateWarehouse(WarehousForm form);
        Task<WarehousForm> GetWarehouseByCode(string code);
        Task<WarehousForm> GetWarehouseById(Guid id);
        Task<DataTable<WarehouseList>> GetWarehouseDataTable(WarehouseFilter filter);
        Task<DataTable<ItemList>> GetWarehouseItemsDataTable(WarehouseFilter filter);
        Task<OperationResult<WarehousForm>> GetWarehouseDetails(Guid Id);
        Task<OperationResult> DeleteWarehouse(Guid id);
        Task<WarehouseFormData> GetWarehouseFormData();
    }
}
